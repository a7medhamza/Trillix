import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../app.routes';

describe('Activate', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<unknown>;
  let page: HTMLElement;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create('/shop/activate/TOKEN');
    fixture = harness.fixture;
    await fixture.whenStable();
    page = fixture.nativeElement;
  });

  async function choose(password: string, repeat = password) {
    for (const [name, value] of [['password', password], ['repeat', repeat]]) {
      const input = page.querySelector<HTMLInputElement>(`input[name=${name}]`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('refuses two different passwords without calling the server', async () => {
    await choose('a-long-password', 'another-password');
    expect(page.querySelector('.error')?.textContent).toContain("The passwords don't match.");
    http.expectNone('/api/admin/auth/activate');
  });

  it("sends the link's token, then goes to the store's sign-in page", async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await choose('a-long-password');
    const req = http.expectOne('/api/admin/auth/activate');
    expect(req.request.body).toEqual({ token: 'TOKEN', password: 'a-long-password' });
    req.flush(null, { status: 204, statusText: 'No Content' });
    expect(navigate).toHaveBeenCalledWith(['/', 'shop', 'login']);
  });

  it('shows why the server refused the link', async () => {
    await choose('a-long-password');
    http.expectOne('/api/admin/auth/activate').flush({ detail: 'This link is invalid or has expired.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(page.querySelector('.error')?.textContent).toContain('This link is invalid or has expired.');
  });
});
