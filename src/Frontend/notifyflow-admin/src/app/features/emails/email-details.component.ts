import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatTableModule } from '@angular/material/table';
import { environment } from '../../../environments/environment';

interface EmailDetail {
  id: string;
  emailRequestId: string;
  eventId: string;
  sourceService: string;
  templateCode: string;
  recipientEmail: string;
  status: string;
  providerMessageId?: string;
  renderedSubject?: string;
  renderedHtml?: string;
  lastError?: string;
  correlationId: string;
  createdAtUtc: string;
  submittedAtUtc?: string;
  deliveredAtUtc?: string;
  attempts: Array<{ attemptId: string; providerName: string; status: string; httpStatusCode?: number; errorMessage?: string; startedAtUtc: string }>;
  events: Array<{ providerEventId: string; eventType: string; eventTimestampUtc: string; isProcessed: boolean }>;
  auditLogs: Array<{ action: string; previousStatus?: string; newStatus?: string; actor: string; notes?: string; createdAtUtc: string }>;
}

@Component({
  selector: 'app-email-details',
  standalone: true,
  imports: [RouterLink, MatCardModule, MatButtonModule, MatTableModule],
  template: `
    <div class="page-container">
      <a mat-button routerLink="/emails">&larr; Back to Email History</a>
      @if (detail(); as d) {
        <h2>Email Details: {{ d.recipientEmail }}</h2>
        <mat-card style="padding: 16px; margin-bottom: 16px;">
          <p><strong>Status:</strong> {{ d.status }} | <strong>Source:</strong> {{ d.sourceService }} | <strong>Template:</strong> {{ d.templateCode }}</p>
          <p><strong>EmailRequestId:</strong> {{ d.emailRequestId }} | <strong>ProviderMessageId:</strong> {{ d.providerMessageId || 'N/A' }}</p>
          <p><strong>CorrelationId:</strong> {{ d.correlationId }}</p>
          @if (d.lastError) {
            <p style="color:#c62828;"><strong>Last Error:</strong> {{ d.lastError }}</p>
          }
        </mat-card>

        <mat-card style="padding: 16px; margin-bottom: 16px;">
          <h3>Rendered HTML Preview ({{ d.renderedSubject }})</h3>
          <div style="border: 1px solid #ddd; padding: 16px; background: #fff;" [innerHTML]="safeHtml()"></div>
        </mat-card>

        <mat-card style="padding: 16px; margin-bottom: 16px;">
          <h3>Provider Attempts ({{ d.attempts.length }})</h3>
          @for (a of d.attempts; track a.attemptId) {
            <p>{{ a.startedAtUtc }} — {{ a.providerName }} — <strong>{{ a.status }}</strong> (HTTP {{ a.httpStatusCode || '-' }}) {{ a.errorMessage || '' }}</p>
          }
        </mat-card>

        <mat-card style="padding: 16px; margin-bottom: 16px;">
          <h3>Webhook Events ({{ d.events.length }})</h3>
          @for (ev of d.events; track ev.providerEventId) {
            <p>{{ ev.eventTimestampUtc }} — <strong>{{ ev.eventType }}</strong> ({{ ev.isProcessed ? 'Processed' : 'Pending' }})</p>
          }
        </mat-card>

        <mat-card style="padding: 16px;">
          <h3>Audit History ({{ d.auditLogs.length }})</h3>
          @for (log of d.auditLogs; track log.createdAtUtc) {
            <p>{{ log.createdAtUtc }} — <strong>{{ log.action }}</strong> ({{ log.previousStatus }} &rarr; {{ log.newStatus }}) by {{ log.actor }}: {{ log.notes }}</p>
          }
        </mat-card>
      }
    </div>
  `
})
export class EmailDetailsComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly sanitizer = inject(DomSanitizer);

  readonly detail = signal<EmailDetail | null>(null);
  readonly safeHtml = signal<SafeHtml>('');

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (id) {
      this.http.get<EmailDetail>(`${environment.apiGatewayUrl}/emails/${id}`).subscribe((res) => {
        this.detail.set(res);
        this.safeHtml.set(this.sanitizer.bypassSecurityTrustHtml(res.renderedHtml ?? ''));
      });
    }
  }
}
