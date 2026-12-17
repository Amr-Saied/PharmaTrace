import { HttpErrorResponse } from '@angular/common/http';
import { Action, messageFor } from './action';

describe('Action', () => {
  it('ignores a second click while the first one is running', async () => {
    const action = new Action();
    const work = vi.fn(() => Promise.resolve());

    expect(await Promise.all([action.run(work), action.run(work)])).toEqual([true, false]);
    expect(work).toHaveBeenCalledTimes(1);
  });

  it('shows a problem and clears it on the next try', async () => {
    const action = new Action();

    expect(await action.run(() => Promise.reject(new Error()))).toBe(false);
    expect(action.problem()).toContain('does not answer');

    expect(await action.run(() => Promise.resolve())).toBe(true);
    expect(action.problem()).toBe('');
  });
});

describe('messageFor', () => {
  it('uses the words of the API when they help the user', () => {
    const duplicate = { title: 'Another location already has this GLN.' };
    const invalid = { title: 'Validation', errors: { Gln: ['The GLN is not correct.'] } };

    expect(messageFor(new HttpErrorResponse({ status: 409, error: duplicate }))).toBe(
      duplicate.title,
    );
    expect(messageFor(new HttpErrorResponse({ status: 400, error: invalid }))).toBe(
      'The GLN is not correct.',
    );
  });

  it('does not show a server problem as a mistake of the user', () => {
    const error = new HttpErrorResponse({ status: 500, error: { title: 'SqlException' } });

    expect(messageFor(error)).toContain('does not answer');
  });
});
