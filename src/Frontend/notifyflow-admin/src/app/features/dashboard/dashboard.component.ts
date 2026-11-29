import { Component } from '@angular/core';
import { MatCardModule } from '@angular/material/card';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [MatCardModule],
  template: `
    <div class="page-container">
      <h2>NotifyFlow Platform Overview</h2>
      <div style="display:grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 16px;">
        <mat-card style="padding: 16px;">
          <mat-card-title>Phase 1 Active</mat-card-title>
          <mat-card-content>
            <p>Ocelot Gateway, EmployeeService, ProductService, and TicketService are ready.</p>
          </mat-card-content>
        </mat-card>
        <mat-card style="padding: 16px;">
          <mat-card-title>Email Metrics</mat-card-title>
          <mat-card-content>
            <p>Email history, quota tracking, and Brevo webhook metrics will be wired in Phases 4–6.</p>
          </mat-card-content>
        </mat-card>
      </div>
    </div>
  `
})
export class DashboardComponent {}
