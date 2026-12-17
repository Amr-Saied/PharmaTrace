import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router } from '@angular/router';
import { AuthService } from '@core/auth/auth.service';
import { messageFor } from '@shared/api/action';
import { BrandComponent } from '@shared/brand/brand.component';
import { ProblemComponent } from '@shared/problem/problem.component';

@Component({
  selector: 'pt-login-page',
  imports: [
    BrandComponent,
    MatFormFieldModule,
    MatInputModule,
    ProblemComponent,
    ReactiveFormsModule,
  ],
  templateUrl: './login-page.component.html',
  styleUrl: './login-page.component.css',
})
export class LoginPageComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });
  protected readonly sending = signal(false);
  protected readonly problem = signal('');
  protected readonly passwordVisible = signal(false);

  protected async signIn(): Promise<void> {
    if (this.sending()) {
      return;
    }

    this.problem.set('');
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.sending.set(true);
    try {
      await this.auth.login(this.form.getRawValue());
      await this.router.navigateByUrl('/');
    } catch (error) {
      this.problem.set(loginMessageFor(error));
    } finally {
      this.sending.set(false);
    }
  }
}

function loginMessageFor(error: unknown): string {
  const status = error instanceof HttpErrorResponse ? error.status : 0;
  switch (status) {
    case 401:
      return 'Email or password is wrong. Check both, then try again.';
    case 403:
      return 'This account is not active. Ask your Admin to activate it.';
    default:
      return messageFor(error);
  }
}
