import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { UsersClient } from '../../core/api/api-client';
import { ApiCommands } from '../../core/api/api-commands';
import { AuthService } from '../../core/auth/auth.service';
import { DialogService } from '../../core/ui/dialog.service';

import { ACCOUNT_DELETION_WARNING, AccountDeletionService } from './account-deletion.service';

describe('AccountDeletionService', () => {
  const users = { deleteMe: vi.fn() };
  const dialogs = { confirm: vi.fn(), prompt: vi.fn() };
  const commands = { run: vi.fn() };
  const auth = { clearSession: vi.fn() };
  let service: AccountDeletionService;

  beforeEach(() => {
    vi.clearAllMocks();
    users.deleteMe.mockReturnValue(of(undefined));
    TestBed.configureTestingModule({
      providers: [
        { provide: UsersClient, useValue: users },
        { provide: DialogService, useValue: dialogs },
        { provide: ApiCommands, useValue: commands },
        { provide: AuthService, useValue: auth },
      ],
    });
    service = TestBed.inject(AccountDeletionService);
  });

  it('warns, asks for the password, deletes the account and ends the session', async () => {
    dialogs.confirm.mockResolvedValue(true);
    dialogs.prompt.mockResolvedValue('Haslo123!');
    commands.run.mockResolvedValue(true);

    await expect(service.deleteAccount()).resolves.toBe(true);

    expect(dialogs.confirm).toHaveBeenCalledWith(
      expect.objectContaining({ message: ACCOUNT_DELETION_WARNING, destructive: true }),
    );
    expect(dialogs.prompt).toHaveBeenCalledWith(expect.objectContaining({ inputType: 'password' }));
    expect(users.deleteMe).toHaveBeenCalledWith({ password: 'Haslo123!' });
    expect(commands.run).toHaveBeenCalledWith(expect.anything(), 'Konto zostało usunięte.');
    expect(auth.clearSession).toHaveBeenCalled();
  });

  it('does nothing when the user changes his mind', async () => {
    dialogs.confirm.mockResolvedValue(false);
    await expect(service.deleteAccount()).resolves.toBe(false);

    dialogs.confirm.mockResolvedValue(true);
    dialogs.prompt.mockResolvedValue(null);
    await expect(service.deleteAccount()).resolves.toBe(false);

    expect(users.deleteMe).not.toHaveBeenCalled();
    expect(auth.clearSession).not.toHaveBeenCalled();
  });

  it('keeps the session when the API refuses (wrong password, unfinished job)', async () => {
    dialogs.confirm.mockResolvedValue(true);
    dialogs.prompt.mockResolvedValue('zle');
    commands.run.mockResolvedValue(false);

    await expect(service.deleteAccount()).resolves.toBe(false);

    expect(auth.clearSession).not.toHaveBeenCalled();
  });
});
