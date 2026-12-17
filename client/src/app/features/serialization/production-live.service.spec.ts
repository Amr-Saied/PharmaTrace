import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthService } from '@core/auth/auth.service';
import { HubConnection, HubConnectionBuilder } from '@microsoft/signalr';
import { ProductionLiveService } from './production-live.service';

describe('ProductionLiveService', () => {
  const start = vi.fn<() => Promise<void>>();
  const stop = vi.fn<() => Promise<void>>();
  const refresh = vi.fn<() => Promise<boolean>>();
  let receive: (id: string) => void;
  let close: () => void;

  beforeEach(() => {
    vi.useFakeTimers();
    start.mockReset().mockResolvedValue();
    refresh.mockReset().mockResolvedValue(true);
    stop.mockReset().mockImplementation(async () => close());
    vi.spyOn(HubConnectionBuilder.prototype, 'build').mockReturnValue({
      start,
      stop,
      on: (_: string, callback: (id: string) => void) => (receive = callback),
      onclose: (callback: () => void) => (close = callback),
    } as unknown as HubConnection);
    TestBed.configureTestingModule({
      providers: [
        {
          provide: AuthService,
          useValue: { user: signal({}), accessToken: signal('token'), refresh },
        },
      ],
    });
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it('tells only about its own batch', async () => {
    const changed = vi.fn();
    const live = TestBed.inject(ProductionLiveService).watch(() => 'b1', changed);
    await vi.advanceTimersByTimeAsync(0);
    expect(live.connected()).toBe(true);
    expect(changed).toHaveBeenCalledTimes(1);

    receive('b2');
    expect(changed).toHaveBeenCalledTimes(1);
    receive('b1');
    expect(changed).toHaveBeenCalledTimes(2);
  });

  it('connects again with a new token, until it is stopped', async () => {
    start.mockRejectedValueOnce(new Error('no answer'));
    const changed = vi.fn();
    const live = TestBed.inject(ProductionLiveService).watch(() => 'b1', changed);
    await vi.advanceTimersByTimeAsync(0);
    expect(live.connected()).toBe(false);

    await vi.advanceTimersByTimeAsync(3000);
    expect(refresh).toHaveBeenCalledTimes(1);
    expect(live.connected()).toBe(true);

    close();
    await vi.advanceTimersByTimeAsync(3000);
    expect(start).toHaveBeenCalledTimes(3);
    expect(changed).toHaveBeenCalledTimes(2);

    live.stop();
    await vi.advanceTimersByTimeAsync(10000);
    expect(start).toHaveBeenCalledTimes(3);
  });
});
