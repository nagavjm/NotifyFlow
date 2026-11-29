import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatButtonModule } from '@angular/material/button';
import { environment } from '../../../environments/environment';
import { AuthService } from '../../core/services/auth.service';

interface QuotaStatus {
  quotaDateUtc: string;
  dailyLimit: number;
  safetyThreshold: number;
  usedCount: number;
  reservedCount: number;
  remainingCount: number;
  percentageUsage: number;
  isSafetyThresholdReached: boolean;
  isLimitReached: boolean;
}

interface DashboardMetrics {
  totalEmails: number;
  submitted: number;
  delivered: number;
  pending: number;
  processing: number;
  failed: number;
  unknown: number;
  bounced: number;
  deferred: number;
  manualReview: number;
  dlqCount: number;
  quota: QuotaStatus;
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [MatCardModule, MatProgressBarModule, MatButtonModule],
  template: `
    <div class="page-container">
      <div style="display:flex; justify-content:space-between; align-items:center; margin-bottom:16px;">
        <h2 style="margin:0;">NotifyFlow Operations Dashboard</h2>
        @if (auth.currentRole() === 'Admin') {
          <button mat-stroked-button color="primary" (click)="load()">Refresh</button>
        }
      </div>

      @if (metrics(); as m) {
        <div style="display:grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 12px; margin-bottom: 24px;">
          <mat-card style="padding:16px;"><div style="font-size:12px;color:#666;">Total Emails</div><div style="font-size:28px;font-weight:600;">{{ m.totalEmails }}</div></mat-card>
          <mat-card style="padding:16px;"><div style="font-size:12px;color:#666;">Submitted</div><div style="font-size:28px;font-weight:600;color:#1565c0;">{{ m.submitted }}</div></mat-card>
          <mat-card style="padding:16px;"><div style="font-size:12px;color:#666;">Delivered</div><div style="font-size:28px;font-weight:600;color:#2e7d32;">{{ m.delivered }}</div></mat-card>
          <mat-card style="padding:16px;"><div style="font-size:12px;color:#666;">Pending / Deferred</div><div style="font-size:28px;font-weight:600;">{{ m.pending + m.deferred }}</div></mat-card>
          <mat-card style="padding:16px;"><div style="font-size:12px;color:#666;">Failed / Bounced</div><div style="font-size:28px;font-weight:600;color:#c62828;">{{ m.failed + m.bounced }}</div></mat-card>
          <mat-card style="padding:16px;"><div style="font-size:12px;color:#666;">Unknown / Review</div><div style="font-size:28px;font-weight:600;color:#ef6c00;">{{ m.unknown + m.manualReview }}</div></mat-card>
          <mat-card style="padding:16px;"><div style="font-size:12px;color:#666;">DLQ Messages</div><div style="font-size:28px;font-weight:600;color:#6a1b9a;">{{ m.dlqCount }}</div></mat-card>
        </div>

        <mat-card style="padding: 20px;">
          <h3 style="margin-top:0;">Daily UTC Email Quota ({{ m.quota.quotaDateUtc }})</h3>
          <p>
            Used: <strong>{{ m.quota.usedCount }}</strong> |
            Reserved: <strong>{{ m.quota.reservedCount }}</strong> |
            Remaining: <strong>{{ m.quota.remainingCount }}</strong> / {{ m.quota.dailyLimit }}
            ({{ m.quota.percentageUsage }}%)
          </p>
          <mat-progress-bar
            mode="determinate"
            [value]="m.quota.percentageUsage"
            [color]="m.quota.isSafetyThresholdReached ? 'warn' : 'primary'">
          </mat-progress-bar>
          @if (m.quota.isLimitReached) {
            <p style="color:#c62828; margin-top:8px;">Daily limit reached — new emails are deferred until next UTC window.</p>
          } @else if (m.quota.isSafetyThresholdReached) {
            <p style="color:#ef6c00; margin-top:8px;">Safety threshold ({{ m.quota.safetyThreshold }}) reached.</p>
          }
        </mat-card>
      } @else {
        <mat-card style="padding: 20px;">
          <p>Sign in as <strong>Admin</strong> to view live EmailDB &amp; Quota metrics, or use Employees / Products / Tickets / Email History from the toolbar.</p>
        </mat-card>
      }
    </div>
  `
})
export class DashboardComponent implements OnInit {
  private readonly http = inject(HttpClient);
  readonly auth = inject(AuthService);
  readonly metrics = signal<DashboardMetrics | null>(null);

  ngOnInit(): void {
    if (this.auth.currentRole() === 'Admin') {
      this.load();
    }
  }

  load(): void {
    this.http
      .get<DashboardMetrics>(`${environment.apiGatewayUrl}/admin/dashboard`)
      .subscribe({ next: (res) => this.metrics.set(res) });
  }
}
