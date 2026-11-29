import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatButtonModule } from '@angular/material/button';
import { MatTableModule } from '@angular/material/table';
import { environment } from '../../../environments/environment';

interface Ticket {
  id: string;
  title: string;
  priority: string;
  status: string;
  requesterEmail: string;
}

@Component({
  selector: 'app-tickets',
  standalone: true,
  imports: [ReactiveFormsModule, MatCardModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule, MatTableModule],
  template: `
    <div class="page-container">
      <h2>Ticket Management</h2>
      <mat-card style="padding: 16px; margin-bottom: 24px;">
        <form [formGroup]="form" (ngSubmit)="create()" style="display:flex; gap: 12px; flex-wrap: wrap;">
          <mat-form-field appearance="outline">
            <mat-label>Title</mat-label>
            <input matInput formControlName="title" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Description</mat-label>
            <input matInput formControlName="description" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Priority</mat-label>
            <mat-select formControlName="priority">
              <mat-option value="Low">Low</mat-option>
              <mat-option value="Medium">Medium</mat-option>
              <mat-option value="High">High</mat-option>
              <mat-option value="Critical">Critical</mat-option>
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Requester Email</mat-label>
            <input matInput formControlName="requesterEmail" type="email" />
          </mat-form-field>
          <button mat-raised-button color="primary" type="submit" [disabled]="form.invalid" style="height: 56px;">
            Create Ticket
          </button>
        </form>
      </mat-card>
      <table mat-table [dataSource]="tickets()" class="mat-elevation-z2 full-width">
        <ng-container matColumnDef="title">
          <th mat-header-cell *matHeaderCellDef>Title</th>
          <td mat-cell *matCellDef="let t">{{ t.title }}</td>
        </ng-container>
        <ng-container matColumnDef="priority">
          <th mat-header-cell *matHeaderCellDef>Priority</th>
          <td mat-cell *matCellDef="let t">{{ t.priority }}</td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let t">{{ t.status }}</td>
        </ng-container>
        <ng-container matColumnDef="requesterEmail">
          <th mat-header-cell *matHeaderCellDef>Requester</th>
          <td mat-cell *matCellDef="let t">{{ t.requesterEmail }}</td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns;"></tr>
      </table>
    </div>
  `
})
export class TicketsComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);

  readonly tickets = signal<Ticket[]>([]);
  readonly columns = ['title', 'priority', 'status', 'requesterEmail'];

  readonly form = this.fb.nonNullable.group({
    title: ['', Validators.required],
    description: ['', Validators.required],
    priority: ['Medium', Validators.required],
    requesterEmail: ['', [Validators.required, Validators.email]]
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<Ticket[]>(`${environment.apiGatewayUrl}/tickets`).subscribe((data) => this.tickets.set(data));
  }

  create(): void {
    if (this.form.invalid) return;
    this.http.post<Ticket>(`${environment.apiGatewayUrl}/tickets`, this.form.getRawValue()).subscribe(() => {
      this.form.reset({ priority: 'Medium' });
      this.load();
    });
  }
}
