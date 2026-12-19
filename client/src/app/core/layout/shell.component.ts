import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Role, roleNames } from '@core/auth/auth.model';
import { AuthService } from '@core/auth/auth.service';
import { BrandComponent } from '@shared/brand/brand.component';

/** Each role has its own short menu. */
const menus: Record<Role, readonly { path: string; text: string }[]> = {
  Admin: [
    { path: '/companies', text: 'Companies' },
    { path: '/products', text: 'Products' },
  ],
  FactoryOperator: [
    { path: '/products', text: 'Products' },
    { path: '/packing', text: 'Packing' },
    { path: '/shipments', text: 'Shipments' },
    { path: '/receiving', text: 'Receiving' },
    { path: '/', text: 'My company' },
  ],
  DistributorUser: [
    { path: '/receiving', text: 'Receiving' },
    { path: '/shipments', text: 'Shipments' },
    { path: '/', text: 'My company' },
  ],
  PharmacyUser: [
    { path: '/receiving', text: 'Receiving' },
    { path: '/shipments', text: 'Shipments' },
    { path: '/', text: 'My company' },
  ],
};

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
  protected readonly menu = computed(() => {
    const user = this.user();
    return user ? menus[user.role] : [];
  });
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
