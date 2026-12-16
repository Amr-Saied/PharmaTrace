import { TestBed } from '@angular/core/testing';
import { AppComponent } from './app.component';

describe('AppComponent', () => {
  it('shows the product name as the page title', async () => {
    const fixture = TestBed.createComponent(AppComponent);
    await fixture.whenStable();

    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('h1')?.textContent).toBe('PharmaTrace');
  });
});
