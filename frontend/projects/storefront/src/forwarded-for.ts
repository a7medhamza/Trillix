/**
 * The X-Forwarded-For to send to the API, which counts orders and logins per last address in it. On Render that would
 * be Render's own proxy for everyone, so send the visitor's address from CF-Connecting-IP, which Render's edge always
 * overwrites. Anywhere else a visitor could fake that header, so it is ignored.
 */
export function forwardedFor(headers: Record<string, string | string[] | undefined>, socketAddress: string | undefined, onRender: boolean): string {
  const visitor = headers['cf-connecting-ip'];
  if (onRender && typeof visitor === 'string' && visitor) return visitor;
  return [headers['x-forwarded-for'], socketAddress].filter(Boolean).join(', ');
}
