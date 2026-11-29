import { Component, inject } from '@angular/core';
import { RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { AuthService } from './core/services/auth.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatToolbarModule, MatButtonModule],
  template: `
    @if (auth.isAuthenticated()) {
      <mat-toolbar color="primary">
        <span style="font-weight: 600; margin-right: 16px;">NotifyFlow</span>
        <a mat-button routerLink="/dashboard" routerLinkActive="active">Dashboard</a>
        <a mat-button routerLink="/employees" routerLinkActive="active">Employees</a>
        <a mat-button routerLink="/products" routerLinkActive="active">Products</a>
        <a mat-button routerLink="/tickets" routerLinkActive="active">Tickets</a>
        <a mat-button routerLink="/emails" routerLinkActive="active">Emails</a>
        <a mat-button routerLink="/templates" routerLinkActive="active">Templates</a>
        @if (auth.currentRole() === 'Admin') {
          <a mat-button routerLink="/unknown" routerLinkActive="active">Unknown</a>
          <a mat-button routerLink="/dlq" routerLinkActive="active">DLQ</a>
        }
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
