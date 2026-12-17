import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';

/** One change that the user starts with a button. It blocks a double click and keeps the problem. */
export class Action {
  readonly sending = signal(false);
  readonly problem = signal('');

  /** Returns true when the change worked. */
  async run(work: () => Promise<void>): Promise<boolean> {
    if (this.sending()) {
      return false;
    }

    this.problem.set('');
    this.sending.set(true);
    try {
      await work();
      return true;
    } catch (error) {
      this.problem.set(messageFor(error));
      return false;
    } finally {
      this.sending.set(false);
    }
  }
}

interface ProblemDetails {
  title?: string;
  errors?: Record<string, string[]>;
}

/** Turns an error from the API into words for the screen. */
export function messageFor(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const details = error.error as ProblemDetails | null;
    const firstError = Object.values(details?.errors ?? {}).flat()[0];

    switch (error.status) {
      case 400:
        return firstError ?? 'Something in the form is wrong. Check it, then try again.';
      case 403:
        return 'You are not allowed to do this.';
      case 404:
        return 'This was not found. Go back, then try again.';
      case 409:
        return details?.title ?? 'This was not saved. Load the page again, then try again.';
    }
  }
  return 'The system does not answer. Check your connection, then try again.';
}
