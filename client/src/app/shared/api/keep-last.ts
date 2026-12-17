import { Resource, Signal, linkedSignal } from '@angular/core';

/** Keeps the last loaded value while the next page loads, so the screen does not jump. */
export function keepLast<T>(resource: Resource<T | undefined>): Signal<T | undefined> {
  return linkedSignal<T | undefined, T | undefined>({
    source: () => (resource.hasValue() ? resource.value() : undefined),
    computation: (value, previous) => value ?? previous?.value,
  });
}
