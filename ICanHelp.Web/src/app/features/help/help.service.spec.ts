import { TestBed } from '@angular/core/testing';

import { ModalService } from '../../core/ui/modal.service';

import { HelpModalComponent } from './help-modal.component';
import { HelpService } from './help.service';

describe('HelpService', () => {
  let close: () => void;
  const modals = {
    open: vi.fn(() => new Promise<null>((resolve) => (close = () => resolve(null)))),
  };

  function create(): HelpService {
    TestBed.configureTestingModule({ providers: [{ provide: ModalService, useValue: modals }] });
    return TestBed.inject(HelpService);
  }

  beforeEach(() => {
    modals.open.mockClear();
  });

  it('opens the help window once at a time', async () => {
    const help = create();

    const first = help.open();
    void help.open();
    close();
    await first;
    void help.open();

    expect(modals.open).toHaveBeenCalledTimes(2);
    expect(modals.open).toHaveBeenCalledWith(HelpModalComponent);
  });
});
