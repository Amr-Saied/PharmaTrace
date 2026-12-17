import { Injectable, Signal, inject, signal } from '@angular/core';
import { AuthService } from '@core/auth/auth.service';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { environment } from '../../../environments/environment';

const pauseInMs = 3000;

export interface LiveWatch {
  readonly connected: Signal<boolean>;
  stop(): void;
}

/** Listens for changes of the production line. The signal has only a batch id, never numbers. */
@Injectable({ providedIn: 'root' })
export class ProductionLiveService {
  private readonly auth = inject(AuthService);

  /** Calls "changed" after every connection too, because a signal can be lost before it. */
  watch(batchId: () => string, changed: () => void): LiveWatch {
    const connected = signal(false);
    const connection = this.createConnection();
    let stopped = false;

    connection.on('batchChanged', (id: string) => {
      if (id === batchId()) {
        changed();
      }
    });

    const run = async (): Promise<void> => {
      const closed = { resolve: (): void => undefined };
      connection.onclose(() => closed.resolve());

      while (!stopped && this.auth.user() !== null) {
        const untilClosed = new Promise<void>((resolve) => (closed.resolve = resolve));
        try {
          await connection.start();
          connected.set(true);
          changed();
          await untilClosed;
        } catch {
          // The API does not answer. The loop tries again.
        }
        connected.set(false);
        if (!stopped) {
          await new Promise((resolve) => setTimeout(resolve, pauseInMs));
          // The API also closes the connection when the access token expires.
          await this.auth.refresh();
        }
      }
    };
    void run();

    return {
      connected,
      stop: () => {
        stopped = true;
        void connection.stop();
      },
    };
  }

  private createConnection(): HubConnection {
    return new HubConnectionBuilder()
      .withUrl(`${environment.hubsBaseUrl}/production`, {
        accessTokenFactory: () => this.auth.accessToken() ?? '',
      })
      .configureLogging(LogLevel.None)
      .build();
  }
}
