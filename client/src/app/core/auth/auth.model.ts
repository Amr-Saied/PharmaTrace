export type Role = 'Admin' | 'FactoryOperator' | 'DistributorUser' | 'PharmacyUser';

export const roleNames: Record<Role, string> = {
  Admin: 'Admin',
  FactoryOperator: 'Factory operator',
  DistributorUser: 'Distributor user',
  PharmacyUser: 'Pharmacy user',
};

export interface User {
  email: string;
  role: Role;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface Session {
  accessToken: string;
  expiresAt: string;
  user: User;
}
