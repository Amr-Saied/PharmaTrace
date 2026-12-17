import { Resource, ResourceRef, Signal, effect, linkedSignal, signal } from '@angular/core';

/** Keeps the last loaded value while the next page loads, so the screen does not jump. */
export function keepLast<T>(resource: Resource<T | undefined>): Signal<T | undefined> {
  return linkedSignal<T | undefined, T | undefined>({
    source: () => (resource.hasValue() ? resource.value() : undefined),
    computation: (value, previous) => value ?? previous?.value,
  });
}

/**
 * Returns a function that loads the resource again. A resource ignores a reload while it is loading,
 * so this one waits and then loads once more. Without it, the last change could be missing.
 */
export function reloadWhenReady(resource: ResourceRef<unknown>): () => void {
  const wanted = signal(false);
  effect(() => {
    if (wanted() && !resource.isLoading()) {
      wanted.set(false);
      resource.reload();
    }
  });
  return () => wanted.set(true);
}
