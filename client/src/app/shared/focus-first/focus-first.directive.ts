import { Directive, ElementRef, afterNextRender, inject } from '@angular/core';

/** Put it on the first field of a form that opens on the screen, so the user can type at once. */
@Directive({ selector: '[ptFocusFirst]' })
export class FocusFirstDirective {
  constructor() {
    const field = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    afterNextRender(() => field.focus());
  }
}
