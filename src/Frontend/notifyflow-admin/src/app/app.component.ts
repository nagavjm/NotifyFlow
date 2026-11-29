import { Component, inject } from '@angular/core';
import { RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AuthService } from './core/services/auth.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatToolbarModule, MatButtonModule, MatIconModule],
  template: `
    @if (auth.isAuthenticated()) {
      <mat-toolbar color="primary">
        <span style="font-weight: 600; margin-right: 24px;">NotifyFlow Admin</span>
        <a mat-button routerLink="/dashboard" routerLinkActive="active">Dashboard</a>
        <a mat-button routerLink="/employees" routerLinkActive="active">Employees</a>
        <a mat-button routerLink="/products" routerLinkActive="active">Products</a>
        <a mat-button routerLink="/tickets" routerLinkActive="active">Tickets</a>
        <span style="flex: 1 1 auto;"></span>
        <span style="font-size: 13px; margin-right: 12px;">{{ auth.currentEmail() }} ({{ auth.currentRole() }})</span>
        <button mat-button (click)="auth.logout()">Logout</button>
      </mat-toolbar>
    }
    <router-outlet />
  `
})
export class AppComponent {
  readonly auth = inject(AuthService);
}
