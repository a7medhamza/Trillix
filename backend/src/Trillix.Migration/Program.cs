using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Trillix.Infrastructure;
using Trillix.Infrastructure.Persistence;

// Applies, in name order, every Scripts/*.sql file not yet listed in dbo.MigrationHistory.
// Each script and its history row commit in one transaction: a script is applied fully or not at all.
// Everything printed is also saved as a snapshot: Logs/yyyyMMddHHmmss_Succeeded.log (or _Failed.log).

var startedAt = DateTime.Now;
var logDirectory = LogsDirectory();
Directory.CreateDirectory(logDirectory);
var logPath = Path.Combine(logDirectory, $"{startedAt:yyyyMMddHHmmss}_Running.log");
var (consoleOut, consoleError) = (Console.Out, Console.Error);
int exitCode;

using (var logFile = TextWriter.Synchronized(new StreamWriter(logPath) { AutoFlush = true }))
{
    Console.SetOut(new TeeWriter(consoleOut, logFile));
    Console.SetError(new TeeWriter(consoleError, logFile));
    try
    {
        exitCode = await RunAsync(args, startedAt);
    }
    catch (Exception ex)
    {
        exitCode = Fail($"Unexpected error, migration stopped: {ex}");
    }
    Log($"Finished: {(exitCode == 0 ? "SUCCEEDED" : "FAILED")} in {(DateTime.Now - startedAt).TotalSeconds:0.0} s.");
    Console.SetOut(consoleOut);
    Console.SetError(consoleError);
}

var snapshotPath = Path.Combine(logDirectory, $"{startedAt:yyyyMMddHHmmss}_{(exitCode == 0 ? "Succeeded" : "Failed")}.log");
File.Move(logPath, snapshotPath);
Console.WriteLine($"Snapshot saved to {snapshotPath}");
return exitCode;

static async Task<int> RunAsync(string[] args, DateTime startedAt)
{
    // Same sources and order as Trillix.Api; the appsettings files are the API's, copied at build time.
    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
        ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production";
    var settings = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: true)
        .AddJsonFile($"appsettings.{environment}.json", optional: true);
    // Only for development, as in the API: a live database must never get this PC's development SuperAdmin.
    if (environment == "Development") settings.AddUserSecrets<Program>(optional: true);
    var config = settings
        .AddEnvironmentVariables()
        .AddCommandLine(args)
        .Build();

    Log($"Trillix migration started {startedAt:yyyy-MM-dd HH:mm:ss} on {Environment.MachineName} (environment: {environment}).");

    var connectionString = config.GetConnectionString("Default");
    if (string.IsNullOrWhiteSpace(connectionString) || !connectionString.Contains('='))
        return Fail("Set ConnectionStrings:Default (user secrets, the ConnectionStrings__Default environment variable, or --ConnectionStrings:Default \"...\").");

    var target = new SqlConnectionStringBuilder(connectionString);   // only server and database are logged, never credentials
    Log($"Target: server {target.DataSource}, database {target.InitialCatalog}.");

    var assembly = typeof(Program).Assembly;
    var scripts = assembly.GetManifestResourceNames()
        .Where(n => n.StartsWith("Scripts/"))
        .Select(n => n["Scripts/".Length..])
        .Order(StringComparer.Ordinal)
        .ToList();

    var namePattern = new Regex(@"^\d{14}_[A-Za-z0-9_]+\.sql$");
    var badNames = scripts.Where(n => !namePattern.IsMatch(n)).ToList();
    if (badNames.Count > 0)
        return Fail($"Script names must look like yyyyMMddHHmmss_Description.sql: {string.Join(", ", badNames)}");
    Log($"{scripts.Count} script(s) built into this release.");

    // shortcut: a line holding only GO inside a /* comment */ or string would also split, rename it if that ever happens.
    var goLine = new Regex(@"^\s*GO\s*(?:--.*)?$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    await using var connection = await OpenOrCreateDatabaseAsync(connectionString);

    Log("Reading history table dbo.MigrationHistory...");
    await new SqlCommand("""
        IF OBJECT_ID(N'dbo.MigrationHistory') IS NULL
        CREATE TABLE dbo.MigrationHistory (
            Id         int IDENTITY(1,1) NOT NULL CONSTRAINT PK_MigrationHistory PRIMARY KEY,
            ScriptName nvarchar(255)     NOT NULL CONSTRAINT UQ_MigrationHistory_ScriptName UNIQUE,
            AppliedAt  datetime2         NOT NULL CONSTRAINT DF_MigrationHistory_AppliedAt DEFAULT SYSUTCDATETIME(),
            AppliedBy  nvarchar(128)     NOT NULL CONSTRAINT DF_MigrationHistory_AppliedBy DEFAULT SUSER_SNAME()
        );
        """, connection).ExecuteNonQueryAsync();

    var applied = new HashSet<string>(StringComparer.Ordinal);
    (string Name, DateTime At)? last = null;
    await using (var reader = await new SqlCommand("SELECT ScriptName, AppliedAt FROM dbo.MigrationHistory ORDER BY Id", connection).ExecuteReaderAsync())
        while (await reader.ReadAsync())
        {
            applied.Add(reader.GetString(0));
            last = (reader.GetString(0), reader.GetDateTime(1));
        }
    Log(last is { } l
        ? $"  {applied.Count} entries already applied; last: {l.Name} on {l.At:yyyy-MM-dd HH:mm:ss} UTC."
        : "  History is empty: this is the first run on this database.");

    var pending = scripts.Where(s => !applied.Contains(s)).ToList();
    if (pending.Count == 0)
        Log("No new scripts to execute.");
    else
    {
        Log($"Scripts to execute ({pending.Count}):");
        for (var i = 0; i < pending.Count; i++) Log($"  {i + 1}. {pending[i]}");
    }

    for (var i = 0; i < pending.Count; i++)
    {
        var script = pending[i];
        using var stream = new StreamReader(assembly.GetManifestResourceStream("Scripts/" + script)!);
        var text = await stream.ReadToEndAsync();

        // Split on GO lines, remembering where each batch starts so errors point at the line in the file.
        var batches = new List<(string Sql, int FirstLine)>();
        var from = 0;
        foreach (var (cutStart, cutEnd) in goLine.Matches(text).Select(m => (m.Index, m.Index + m.Length)).Append((text.Length, text.Length)))
        {
            if (!string.IsNullOrWhiteSpace(text[from..cutStart]))
                batches.Add((text[from..cutStart], text.AsSpan(0, from).Count('\n') + 1));
            from = cutEnd;
        }

        Log($"Executing [{i + 1}/{pending.Count}] {script} ({batches.Count} batch(es))...");
        var timer = Stopwatch.StartNew();
        var batch = 0;
        await using var transaction = connection.BeginTransaction();
        try
        {
            for (batch = 1; batch <= batches.Count; batch++)
                await new SqlCommand(batches[batch - 1].Sql, connection, transaction) { CommandTimeout = 0 }.ExecuteNonQueryAsync();

            await RecordAsync(connection, transaction, script);
            await transaction.CommitAsync();
            Log($"  OK {script} ({timer.ElapsedMilliseconds} ms).");
        }
        catch (SqlException ex)
        {
            // Disposing the transaction rolls the script back; later scripts are not run.
            var line = batches[batch - 1].FirstLine + ex.LineNumber - 1;
            Fail($"  FAILED {script} at line {line} (batch {batch}, SQL error {ex.Number}): {ex.Message}");
            Log($"  {script} was rolled back: none of its changes were kept.");
            var skipped = pending.Skip(i + 1).ToList();
            if (skipped.Count > 0) Log($"  Not executed: {string.Join(", ", skipped)}.");
            return Fail($"Migration FAILED at {script}: {i} of {pending.Count} script(s) executed successfully.");
        }
    }

    if (pending.Count > 0) Log($"All {pending.Count} script(s) executed successfully.");

    // Recorded in MigrationHistory like a script, so it runs on the first successful run only.
    const string seedSuperAdmin = "SeedSuperAdmin";
    if (!applied.Contains(seedSuperAdmin))
    {
        Log("Seeding the first SuperAdmin (first run only)...");
        await using var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(config)
            .AddLogging(l => l.AddSimpleConsole(o => o.SingleLine = true).AddFilter("Microsoft", LogLevel.Warning))
            .AddInfrastructure(config, imagesPath: Path.GetTempPath()) // images are not used here
            .BuildServiceProvider();

        // Not recorded when skipped, so the next run tries again once the SeedSuperAdmin settings are set.
        if (!await SuperAdminSeeder.SeedAsync(services))
            return Fail("Scripts are applied, but no SuperAdmin exists: set SeedSuperAdmin:Email, SeedSuperAdmin:Password (min 12 characters) and SeedSuperAdmin:FullName, then run again.");

        await RecordAsync(connection, null, seedSuperAdmin);
        Log($"  OK {seedSuperAdmin}.");
    }

    Log("Database is up to date.");
    return 0;
}

static void Log(string message) => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {message}");

static int Fail(string message)
{
    Console.Error.WriteLine($"[{DateTime.Now:HH:mm:ss}] ERROR {message.TrimStart()}");
    return 1;
}

// Running from source: Logs/ in the project folder. Deployed (project folder absent): Logs/ next to the exe.
static string LogsDirectory()
{
    var projectDirectory = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "ProjectDirectory")?.Value;
    return Path.Combine(Directory.Exists(projectDirectory) ? projectDirectory : AppContext.BaseDirectory, "Logs");
}

static async Task RecordAsync(SqlConnection connection, SqlTransaction? transaction, string name)
{
    var record = new SqlCommand("INSERT INTO dbo.MigrationHistory (ScriptName) VALUES (@name)", connection, transaction);
    record.Parameters.AddWithValue("@name", name);
    await record.ExecuteNonQueryAsync();
}

static async Task<SqlConnection> OpenOrCreateDatabaseAsync(string connectionString)
{
    var connection = new SqlConnection(connectionString);
    try
    {
        await connection.OpenAsync();
        return connection;
    }
    catch (SqlException ex) when (ex.Errors.Cast<SqlError>().Any(e => e.Number == 4060)) // 4060: cannot open database
    {
        SqlConnection.ClearPool(connection); // otherwise the pool replays the failure for a few seconds

        var target = new SqlConnectionStringBuilder(connectionString);
        var database = target.InitialCatalog;
        if (string.IsNullOrEmpty(database)) throw;

        await using (var master = new SqlConnection(new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" }.ConnectionString))
        {
            await master.OpenAsync();
            var create = new SqlCommand("IF DB_ID(@name) IS NULL BEGIN DECLARE @sql nvarchar(300) = N'CREATE DATABASE ' + QUOTENAME(@name); EXEC(@sql); END", master);
            create.Parameters.AddWithValue("@name", database);
            await create.ExecuteNonQueryAsync();
        }
        Log($"Database {database} did not exist: created it.");

        await connection.OpenAsync();
        return connection;
    }
}

/// <summary>Writes to the console and to the snapshot file at the same time.</summary>
sealed class TeeWriter(TextWriter console, TextWriter file) : TextWriter
{
    public override Encoding Encoding => console.Encoding;
    public override void Write(char value) { console.Write(value); file.Write(value); }
    public override void Write(string? value) { console.Write(value); file.Write(value); }
    public override void WriteLine(string? value) { console.WriteLine(value); file.WriteLine(value); }
    public override void Flush() { console.Flush(); file.Flush(); }
}
