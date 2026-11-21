import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';

import type { UserDto } from '../../core/api/api-client';
import { AuthService } from '../../core/auth/auth.service';
import { ToastService } from '../../core/ui/toast.service';

import { DemoAccountsComponent } from './demo-accounts.component';
import type { DemoAccount } from './help-content';
import { DEMO_ACCOUNTS } from './help-content';

describe('DemoAccountsComponent', () => {
  const toast = { success: vi.fn() };
  let signIn$: Subject<UserDto>;
  const auth = { isAuthenticated: signal(false), signIn: vi.fn(() => signIn$) };

  function create(): { component: DemoAccountsComponent; element: HTMLElement; render: () => void } {
    TestBed.configureTestingModule({
      imports: [DemoAccountsComponent],
      providers: [
        { provide: AuthService, useValue: auth },
        { provide: ToastService, useValue: toast },
      ],
    });
    const fixture = TestBed.createComponent(DemoAccountsComponent);
    fixture.detectChanges();
    return {
      component: fixture.componentInstance,
      element: fixture.nativeElement as HTMLElement,
      render: () => fixture.detectChanges(),
    };
  }

  beforeEach(() => {
    vi.clearAllMocks();
    signIn$ = new Subject<UserDto>();
    auth.isAuthenticated.set(false);
  });

  it('lists the client and the helper with their credentials', () => {
    const { element } = create();

    const cards = element.querySelectorAll('.demo-account');
    expect(cards).toHaveLength(2);
    expect(element.textContent).toContain('anna@test.pl');
    expect(element.textContent).toContain('marek@test.pl');
    expect(element.querySelectorAll('ion-button')).toHaveLength(2);
  });

  it('signs in with one click, confirms and tells the parent', () => {
    const { component } = create();
    const signedIn: DemoAccount[] = [];
    component.signedIn.subscribe((account) => signedIn.push(account));
    const anna = DEMO_ACCOUNTS[0];

    component.signInAs(anna);
    component.signInAs(DEMO_ACCOUNTS[1]); // drugi klik w trakcie – ignorowany
    signIn$.next({} as UserDto);

    expect(auth.signIn).toHaveBeenCalledExactlyOnceWith('anna@test.pl', anna.password);
    expect(toast.success).toHaveBeenCalledWith('Zalogowano jako Anna Kowalska (konto testowe).');
    expect(signedIn).toEqual([anna]);
  });

  it('only shows the credentials to a signed-in user', () => {
    auth.isAuthenticated.set(true);
    const { component, element } = create();

    component.signInAs(DEMO_ACCOUNTS[0]);

    expect(element.querySelectorAll('ion-button')).toHaveLength(0);
    expect(element.querySelector('.demo-note')).not.toBeNull();
    expect(auth.signIn).not.toHaveBeenCalled();
  });
});
