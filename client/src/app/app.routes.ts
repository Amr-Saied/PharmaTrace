import { Routes } from '@angular/router';
import { loggedInGuard, loggedOutGuard } from '@core/auth/auth.guard';

export const routes: Routes = [
  {
    path: 'login',
    title: 'Sign in · PharmaTrace',
    canActivate: [loggedOutGuard],
    loadComponent: () =>
      import('@features/identity/login-page/login-page.component').then(
        (file) => file.LoginPageComponent,
      ),
  },
  {
    path: '',
    canActivate: [loggedInGuard],
    loadComponent: () => import('@core/layout/shell.component').then((file) => file.ShellComponent),
    children: [
      {
        path: '',
        title: 'PharmaTrace',
        loadComponent: () =>
          import('@features/home/home-page/home-page.component').then(
            (file) => file.HomePageComponent,
          ),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
