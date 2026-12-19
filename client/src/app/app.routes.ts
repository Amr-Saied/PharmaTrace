import { Routes } from '@angular/router';
import {
  changePasswordGuard,
  homeGuard,
  loggedInGuard,
  loggedOutGuard,
  roleGuard,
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
        canActivate: [roleGuard('Admin')],
        loadComponent: () =>
          import('@features/identity/companies-page/companies-page.component').then(
            (file) => file.CompaniesPageComponent,
          ),
      },
      {
        path: 'companies/:id',
        title: 'Company · PharmaTrace',
        canActivate: [roleGuard('Admin')],
        loadComponent: () =>
          import('@features/identity/company-page/company-page.component').then(
            (file) => file.CompanyPageComponent,
          ),
      },
      {
        path: 'products',
        title: 'Products · PharmaTrace',
        canActivate: [roleGuard('Admin', 'FactoryOperator')],
        loadComponent: () =>
          import('@features/catalog/products-page/products-page.component').then(
            (file) => file.ProductsPageComponent,
          ),
      },
      {
        path: 'products/:id',
        title: 'Product · PharmaTrace',
        canActivate: [roleGuard('Admin', 'FactoryOperator')],
        loadComponent: () =>
          import('@features/catalog/product-page/product-page.component').then(
            (file) => file.ProductPageComponent,
          ),
      },
      {
        path: 'batches/:id',
        title: 'Batch · PharmaTrace',
        canActivate: [roleGuard('Admin', 'FactoryOperator')],
        loadComponent: () =>
          import('@features/serialization/batch-page/batch-page.component').then(
            (file) => file.BatchPageComponent,
          ),
      },
      {
        path: 'packing',
        title: 'Packing · PharmaTrace',
        canActivate: [roleGuard('FactoryOperator')],
        loadComponent: () =>
          import('@features/packing/packing-page/packing-page.component').then(
            (file) => file.PackingPageComponent,
          ),
      },
      {
        path: 'packing/cartons/:id',
        title: 'Carton · PharmaTrace',
        canActivate: [roleGuard('FactoryOperator')],
        loadComponent: () =>
          import('@features/packing/carton-page/carton-page.component').then(
            (file) => file.CartonPageComponent,
          ),
      },
      {
        path: 'packing/pallets/:id',
        title: 'Pallet · PharmaTrace',
        canActivate: [roleGuard('FactoryOperator')],
        loadComponent: () =>
          import('@features/packing/pallet-page/pallet-page.component').then(
            (file) => file.PalletPageComponent,
          ),
      },
      {
        path: 'shipments',
        title: 'Shipments · PharmaTrace',
        canActivate: [roleGuard('FactoryOperator', 'DistributorUser', 'PharmacyUser')],
        loadComponent: () =>
          import('@features/logistics/shipments-page/shipments-page.component').then(
            (file) => file.ShipmentsPageComponent,
          ),
      },
      {
        path: 'shipments/new',
        title: 'New shipment · PharmaTrace',
        canActivate: [roleGuard('FactoryOperator', 'DistributorUser', 'PharmacyUser')],
        loadComponent: () =>
          import('@features/logistics/new-shipment-page/new-shipment-page.component').then(
            (file) => file.NewShipmentPageComponent,
          ),
      },
      {
        path: 'receiving',
        title: 'Receiving · PharmaTrace',
        canActivate: [roleGuard('FactoryOperator', 'DistributorUser', 'PharmacyUser')],
        loadComponent: () =>
          import('@features/logistics/receiving-page/receiving-page.component').then(
            (file) => file.ReceivingPageComponent,
          ),
      },
      {
        path: 'receiving/:id',
        title: 'Receive shipment · PharmaTrace',
        canActivate: [roleGuard('FactoryOperator', 'DistributorUser', 'PharmacyUser')],
        loadComponent: () =>
          import('@features/logistics/receive-page/receive-page.component').then(
            (file) => file.ReceivePageComponent,
          ),
      },
      {
        path: 'shipments/:id',
        title: 'Shipment · PharmaTrace',
        canActivate: [roleGuard('FactoryOperator', 'DistributorUser', 'PharmacyUser')],
        loadComponent: () =>
          import('@features/logistics/shipment-page/shipment-page.component').then(
            (file) => file.ShipmentPageComponent,
          ),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
