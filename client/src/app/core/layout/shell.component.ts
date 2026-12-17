import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { roleNames } from '@core/auth/auth.model';
import { AuthService } from '@core/auth/auth.service';
import { BrandComponent } from '@shared/brand/brand.component';

/** The frame around every screen after login. */
@Component({
  selector: 'pt-shell',
  imports: [BrandComponent, RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.css',
})
export class ShellComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly user = this.auth.user;
  protected readonly roleName = computed(() => {
    const user = this.user();
    return user ? roleNames[user.role] : '';
  });
  protected readonly isAdmin = computed(() => this.user()?.role === 'Admin');
  protected readonly signOutFailed = signal(false);

  protected async signOut(): Promise<void> {
    this.signOutFailed.set(false);
    try {
      await this.auth.logout();
      await this.router.navigateByUrl('/login');
    } catch {
      this.signOutFailed.set(true);
    }
  }
}
