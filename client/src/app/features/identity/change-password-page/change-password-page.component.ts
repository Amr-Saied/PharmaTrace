import { Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '@core/auth/auth.service';
import { Action } from '@shared/api/action';
import { BrandComponent } from '@shared/brand/brand.component';
import { ProblemComponent } from '@shared/problem/problem.component';

@Component({
  selector: 'pt-change-password-page',
  imports: [
    BrandComponent,
    MatFormFieldModule,
    MatInputModule,
    ProblemComponent,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './change-password-page.component.html',
  styleUrl: './change-password-page.component.css',
})
export class ChangePasswordPageComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly user = this.auth.user;
  protected readonly isTemporary = computed(() => this.user()?.mustChangePassword ?? false);
  protected readonly change = new Action();
  protected readonly visible = signal(false);
  protected readonly form = inject(NonNullableFormBuilder).group({
    currentPassword: ['', Validators.required],
    newPassword: ['', [Validators.required, Validators.minLength(12)]],
  });

  protected async save(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    if (await this.change.run(() => this.auth.changePassword(this.form.getRawValue()))) {
      await this.router.navigateByUrl('/');
    }
  }

  protected async signOut(): Promise<void> {
    if (await this.change.run(() => this.auth.logout())) {
      await this.router.navigateByUrl('/login');
    }
  }
}
