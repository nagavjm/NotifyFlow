import { Injectable, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { tap } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface LoginResponse {
  accessToken: string;
  email: string;
  role: string;
  expiresAtUtc: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly tokenKey = 'notifyflow_token';
  private readonly roleKey = 'notifyflow_role';
  private readonly emailKey = 'notifyflow_email';

  readonly isAuthenticated = signal<boolean>(!!localStorage.getItem(this.tokenKey));
  readonly currentRole = signal<string | null>(localStorage.getItem(this.roleKey));
  readonly currentEmail = signal<string | null>(localStorage.getItem(this.emailKey));

  constructor(private http: HttpClient, private router: Router) {}

  login(email: string, password: string) {
    return this.http
      .post<LoginResponse>(`${environment.apiGatewayUrl}/auth/login`, { email, password })
      .pipe(
        tap((res) => {
          localStorage.setItem(this.tokenKey, res.accessToken);
          localStorage.setItem(this.roleKey, res.role);
          localStorage.setItem(this.emailKey, res.email);
          this.isAuthenticated.set(true);
          this.currentRole.set(res.role);
          this.currentEmail.set(res.email);
        })
      );
  }

  logout(): void {
    localStorage.removeItem(this.tokenKey);
    localStorage.removeItem(this.roleKey);
    localStorage.removeItem(this.emailKey);
    this.isAuthenticated.set(false);
    this.currentRole.set(null);
    this.currentEmail.set(null);
    this.router.navigate(['/login']);
  }

  getToken(): string | null {
    return localStorage.getItem(this.tokenKey);
  }
}
