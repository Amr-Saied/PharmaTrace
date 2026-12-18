import { Role } from '@core/auth/auth.model';

export type CompanyType = 'Factory' | 'Distributor' | 'Pharmacy';

export const companyTypes: readonly CompanyType[] = ['Factory', 'Distributor', 'Pharmacy'];

export interface Company {
  id: string;
  name: string;
  type: CompanyType;
  isActive: boolean;
  /** Only a factory has one. Its carton codes (SSCC) start with it. */
  gs1Prefix: string | null;
}

export interface Location {
  id: string;
  companyId: string;
  gln: string;
  name: string;
}

export interface CompanyUser {
  id: string;
  companyId: string | null;
  email: string;
  role: Role;
  isActive: boolean;
  mustChangePassword: boolean;
}

export interface TemporaryPassword {
  userId: string;
  email: string;
  temporaryPassword: string;
}
