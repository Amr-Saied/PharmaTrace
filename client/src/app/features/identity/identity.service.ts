import { HttpClient, HttpResourceRef, httpResource } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Page } from '@shared/api/page.model';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Company, CompanyType, CompanyUser, Location, TemporaryPassword } from './identity.model';

const apiUrl = `${environment.apiBaseUrl}/v1`;

type Read<T> = HttpResourceRef<T | undefined>;

/** The "read" methods load again when a signal inside them changes. Call them from a field. */
@Injectable({ providedIn: 'root' })
export class IdentityService {
  private readonly http = inject(HttpClient);

  readCompanies(search: () => string, page: () => number): Read<Page<Company>> {
    return httpResource(() => ({
      url: `${apiUrl}/companies`,
      params: { search: search(), page: page() },
    }));
  }

  readCompany(id: () => string): Read<Company> {
    return httpResource(() => `${apiUrl}/companies/${id()}`);
  }

  /** Without a company id, a normal user gets the locations of their own company. */
  readLocations(page: () => number, companyId?: () => string): Read<Page<Location>> {
    return httpResource(() => ({
      url: `${apiUrl}/locations`,
      params: { page: page(), ...(companyId && { companyId: companyId() }) },
    }));
  }

  readUsers(page: () => number, companyId: () => string): Read<Page<CompanyUser>> {
    return httpResource(() => ({
      url: `${apiUrl}/users`,
      params: { page: page(), companyId: companyId() },
    }));
  }

  addCompany(company: { name: string; type: CompanyType }): Promise<Company> {
    return firstValueFrom(this.http.post<Company>(`${apiUrl}/companies`, company));
  }

  setCompanyActive(id: string, isActive: boolean): Promise<Company> {
    return firstValueFrom(this.http.put<Company>(`${apiUrl}/companies/${id}/active`, { isActive }));
  }

  setGs1Prefix(id: string, gs1Prefix: string): Promise<Company> {
    return firstValueFrom(
      this.http.put<Company>(`${apiUrl}/companies/${id}/gs1-prefix`, { gs1Prefix }),
    );
  }

  addLocation(location: { companyId: string; gln: string; name: string }): Promise<Location> {
    return firstValueFrom(this.http.post<Location>(`${apiUrl}/locations`, location));
  }

  addUser(user: { companyId: string; email: string }): Promise<TemporaryPassword> {
    return firstValueFrom(this.http.post<TemporaryPassword>(`${apiUrl}/users`, user));
  }

  setUserActive(id: string, isActive: boolean): Promise<CompanyUser> {
    return firstValueFrom(this.http.put<CompanyUser>(`${apiUrl}/users/${id}/active`, { isActive }));
  }

  resetPassword(id: string): Promise<TemporaryPassword> {
    return firstValueFrom(
      this.http.post<TemporaryPassword>(`${apiUrl}/users/${id}/reset-password`, null),
    );
  }
}
