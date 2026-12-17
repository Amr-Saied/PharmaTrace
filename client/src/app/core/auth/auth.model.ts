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
  /** The Admin has no company. */
  companyName: string | null;
  mustChangePassword: boolean;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

export interface Session {
  accessToken: string;
  expiresAt: string;
  user: User;
}
