import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatTableModule } from '@angular/material/table';
import { environment } from '../../../environments/environment';

interface UnknownEmail {
  id: string;
  emailRequestId: string;
  sourceService: string;
  templateCode: string;
  recipientEmail: string;
  status: string;
  lastError?: string;
  createdAtUtc: string;
}

@Component({
  selector: 'app-unknown-emails',
  standalone: true,
  imports: [FormsModule, MatCardModule, MatButtonModule, MatCheckboxModule, MatTableModule],
  template: `
    <div class="page-container">
      <h2>Unknown &amp; Manual Review Emails</h2>
      <mat-card style="padding: 16px; margin-bottom: 16px; background: #fff8e1;">
        <strong>Duplicate-Risk Warning:</strong> Emails in <code>Unknown</code> or <code>ManualReview</code> may have already been accepted by Brevo during a network timeout.
        Check provider logs/webhooks before triggering a controlled resend.
        <div style="margin-top: 8px;">
          <mat-checkbox [(ngModel)]="acknowledgeRisk">I acknowledge the duplicate-email risk</mat-checkbox>
        </div>
      </mat-card>

      @if (message()) {
        <p style="color:#1565c0;">{{ message() }}</p>
      }

      <table mat-table [dataSource]="items()" class="mat-elevation-z2 full-width">
        <ng-container matColumnDef="recipientEmail">
          <th mat-header-cell *matHeaderCellDef>Recipient</th>
          <td mat-cell *matCellDef="let e">{{ e.recipientEmail }}</td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let e">{{ e.status }}</td>
        </ng-container>
        <ng-container matColumnDef="lastError">
          <th mat-header-cell *matHeaderCellDef>Error</th>
          <td mat-cell *matCellDef="let e">{{ e.lastError }}</td>
        </ng-container>
        <ng-container matColumnDef="actions">
          <th mat-header-cell *matHeaderCellDef>Controlled Resend</th>
          <td mat-cell *matCellDef="let e">
            <button mat-raised-button color="warn" [disabled]="!acknowledgeRisk" (click)="resend(e.id)">
              Resend
            </button>
          </td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns;"></tr>
      </table>
    </div>
  `
})
export class UnknownEmailsComponent implements OnInit {
  private readonly http = inject(HttpClient);
  readonly items = signal<UnknownEmail[]>([]);
  readonly message = signal<string | null>(null);
  readonly columns = ['recipientEmail', 'status', 'lastError', 'actions'];
  acknowledgeRisk = false;

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<UnknownEmail[]>(`${environment.apiGatewayUrl}/admin/unknown`).subscribe((res) => this.items.set(res));
  }

  resend(id: string): void {
    this.http
      .post<{ succeeded: boolean; newStatus: string }>(`${environment.apiGatewayUrl}/admin/unknown/${id}/resend`, {
        acknowledgeDuplicateRisk: this.acknowledgeRisk,
        reason: 'Manual resend from Admin UI'
      })
      .subscribe((res) => {
        this.message.set(`Resend result: ${res.newStatus}`);
        this.load();
      });
  }
}
