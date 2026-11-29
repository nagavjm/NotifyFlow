import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatTableModule } from '@angular/material/table';
import { environment } from '../../../environments/environment';

interface DlqMessage {
  sequenceNumber: number;
  messageId: string;
  correlationId?: string;
  deadLetterReason?: string;
  deadLetterErrorDescription?: string;
  deliveryCount: number;
  enqueuedTimeUtc: string;
}

@Component({
  selector: 'app-dlq',
  standalone: true,
  imports: [MatCardModule, MatButtonModule, MatTableModule],
  template: `
    <div class="page-container">
      <div style="display:flex; justify-content:space-between; align-items:center; margin-bottom:16px;">
        <h2 style="margin:0;">Dead-Letter Queue (DLQ) Management</h2>
        <button mat-stroked-button color="primary" (click)="load()">Refresh</button>
      </div>

      <table mat-table [dataSource]="messages()" class="mat-elevation-z2 full-width">
        <ng-container matColumnDef="sequenceNumber">
          <th mat-header-cell *matHeaderCellDef>Seq #</th>
          <td mat-cell *matCellDef="let m">{{ m.sequenceNumber }}</td>
        </ng-container>
        <ng-container matColumnDef="messageId">
          <th mat-header-cell *matHeaderCellDef>MessageId</th>
          <td mat-cell *matCellDef="let m">{{ m.messageId }}</td>
        </ng-container>
        <ng-container matColumnDef="deadLetterReason">
          <th mat-header-cell *matHeaderCellDef>Reason</th>
          <td mat-cell *matCellDef="let m">{{ m.deadLetterReason }} — {{ m.deadLetterErrorDescription }}</td>
        </ng-container>
        <ng-container matColumnDef="actions">
          <th mat-header-cell *matHeaderCellDef>Replay</th>
          <td mat-cell *matCellDef="let m">
            <button mat-raised-button color="primary" (click)="replay(m.sequenceNumber)">Replay</button>
          </td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns;"></tr>
      </table>
    </div>
  `
})
export class DlqComponent implements OnInit {
  private readonly http = inject(HttpClient);
  readonly messages = signal<DlqMessage[]>([]);
  readonly columns = ['sequenceNumber', 'messageId', 'deadLetterReason', 'actions'];

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<DlqMessage[]>(`${environment.apiGatewayUrl}/admin/dlq`).subscribe((res) => this.messages.set(res));
  }

  replay(seq: number): void {
    this.http.post(`${environment.apiGatewayUrl}/admin/dlq/${seq}/replay`, {}).subscribe(() => this.load());
  }
}
