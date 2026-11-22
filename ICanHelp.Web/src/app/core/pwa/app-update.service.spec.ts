import { TestBed } from '@angular/core/testing';
import { SwUpdate } from '@angular/service-worker';
import type { VersionEvent } from '@angular/service-worker';
import { ToastController } from '@ionic/angular';
import { Subject } from 'rxjs';

import { AppUpdateService } from './app-update.service';

describe('AppUpdateService', () => {
  const versionUpdates = new Subject<VersionEvent>();
  const swUpdate = {
    isEnabled: true,
    versionUpdates,
    unrecoverable: new Subject<unknown>(),
    checkForUpdate: vi.fn(() => Promise.resolve(false)),
  };
  const toast = { present: vi.fn(() => Promise.resolve()) };
  const toasts = { create: vi.fn(() => Promise.resolve(toast)) };

  function create(enabled = true): AppUpdateService {
    swUpdate.isEnabled = enabled;
    TestBed.configureTestingModule({
      providers: [
        { provide: SwUpdate, useValue: swUpdate },
        { provide: ToastController, useValue: toasts },
      ],
    });
    return TestBed.inject(AppUpdateService);
  }

  beforeEach(() => vi.clearAllMocks());

  it('checks for an update and offers a reload once a new version is ready', async () => {
    create().start();
    expect(swUpdate.checkForUpdate).toHaveBeenCalled();

    versionUpdates.next({ type: 'VERSION_READY' } as VersionEvent);
    versionUpdates.next({ type: 'VERSION_READY' } as VersionEvent);
    await vi.waitFor(() => expect(toast.present).toHaveBeenCalledTimes(1));

    const options = toasts.create.mock.calls[0] as unknown as [{ message: string; buttons: { text: string }[] }];
    expect(options[0].message).toContain('nowa wersja');
    expect(options[0].buttons.map((b) => b.text)).toEqual(['Odśwież', 'Później']);
  });

  it('does nothing without a service worker (ng serve)', () => {
    create(false).start();
    expect(swUpdate.checkForUpdate).not.toHaveBeenCalled();
  });
});
