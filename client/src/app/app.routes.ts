import { Routes } from '@angular/router';
import {
  adminGuard,
  changePasswordGuard,
  homeGuard,
  loggedInGuard,
  loggedOutGuard,
} from '@core/auth/auth.guard';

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
    path: 'change-password',
    title: 'Change password · PharmaTrace',
    canActivate: [changePasswordGuard],
    loadComponent: () =>
      import('@features/identity/change-password-page/change-password-page.component').then(
        (file) => file.ChangePasswordPageComponent,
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
        canActivate: [homeGuard],
        loadComponent: () =>
          import('@features/home/home-page/home-page.component').then(
            (file) => file.HomePageComponent,
          ),
      },
      {
        path: 'companies',
        title: 'Companies · PharmaTrace',
        canActivate: [adminGuard],
        loadComponent: () =>
          import('@features/identity/companies-page/companies-page.component').then(
            (file) => file.CompaniesPageComponent,
          ),
      },
      {
        path: 'companies/:id',
        title: 'Company · PharmaTrace',
        canActivate: [adminGuard],
        loadComponent: () =>
          import('@features/identity/company-page/company-page.component').then(
            (file) => file.CompanyPageComponent,
          ),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
