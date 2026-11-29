import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatButtonModule } from '@angular/material/button';
import { MatTableModule } from '@angular/material/table';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { environment } from '../../../environments/environment';

interface EmailSummary {
  id: string;
  emailRequestId: string;
  sourceService: string;
  templateCode: string;
  recipientEmail: string;
  status: string;
  providerMessageId?: string;
  retryCount: number;
  createdAtUtc: string;
}

interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

@Component({
  selector: 'app-email-history',
  standalone: true,
  imports: [
    ReactiveFormsModule, RouterLink, MatCardModule, MatFormFieldModule,
    MatInputModule, MatSelectModule, MatButtonModule, MatTableModule, MatPaginatorModule
  ],
  template: `
    <div class="page-container">
      <h2>Email History</h2>
      <mat-card style="padding: 16px; margin-bottom: 16px;">
        <form [formGroup]="filters" (ngSubmit)="search(1)" style="display:flex; gap:12px; flex-wrap:wrap; align-items:center;">
          <mat-form-field appearance="outline">
            <mat-label>Search (Email / RequestId / MsgId)</mat-label>
            <input matInput formControlName="search" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Status</mat-label>
            <mat-select formControlName="status">
              <mat-option value="">All</mat-option>
              <mat-option value="Pending">Pending</mat-option>
              <mat-option value="Processing">Processing</mat-option>
              <mat-option value="Submitted">Submitted</mat-option>
              <mat-option value="Delivered">Delivered</mat-option>
              <mat-option value="Failed">Failed</mat-option>
              <mat-option value="Unknown">Unknown</mat-option>
              <mat-option value="Bounced">Bounced</mat-option>
              <mat-option value="Deferred">Deferred</mat-option>
              <mat-option value="ManualReview">ManualReview</mat-option>
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Source Service</mat-label>
            <mat-select formControlName="sourceService">
              <mat-option value="">All</mat-option>
              <mat-option value="EmployeeService">EmployeeService</mat-option>
              <mat-option value="ProductService">ProductService</mat-option>
              <mat-option value="TicketService">TicketService</mat-option>
            </mat-select>
          </mat-form-field>
          <button mat-raised-button color="primary" type="submit" style="height: 56px;">Search</button>
        </form>
      </mat-card>

      <table mat-table [dataSource]="items()" class="mat-elevation-z2 full-width">
        <ng-container matColumnDef="recipientEmail">
          <th mat-header-cell *matHeaderCellDef>Recipient</th>
          <td mat-cell *matCellDef="let e">
            <a [routerLink]="['/emails', e.id]">{{ e.recipientEmail }}</a>
          </td>
        </ng-container>
        <ng-container matColumnDef="templateCode">
          <th mat-header-cell *matHeaderCellDef>Template</th>
          <td mat-cell *matCellDef="let e">{{ e.templateCode }}</td>
        </ng-container>
        <ng-container matColumnDef="sourceService">
          <th mat-header-cell *matHeaderCellDef>Source</th>
          <td mat-cell *matCellDef="let e">{{ e.sourceService }}</td>
        </ng-container>
        <ng-container matColumnDef="status">
          <th mat-header-cell *matHeaderCellDef>Status</th>
          <td mat-cell *matCellDef="let e">{{ e.status }}</td>
        </ng-container>
        <ng-container matColumnDef="createdAtUtc">
          <th mat-header-cell *matHeaderCellDef>Created (UTC)</th>
          <td mat-cell *matCellDef="let e">{{ e.createdAtUtc }}</td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns;"></tr>
      </table>

      <mat-paginator
        [length]="totalCount()"
        [pageSize]="pageSize()"
        [pageIndex]="page() - 1"
        [pageSizeOptions]="[10, 20, 50]"
        (page)="onPage($event)">
      </mat-paginator>
    </div>
  `
})
export class EmailHistoryComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);

  readonly items = signal<EmailSummary[]>([]);
  readonly totalCount = signal(0);
  readonly page = signal(1);
  readonly pageSize = signal(20);
  readonly columns = ['recipientEmail', 'templateCode', 'sourceService', 'status', 'createdAtUtc'];

  readonly filters = this.fb.nonNullable.group({
    search: [''],
    status: [''],
    sourceService: ['']
  });

  ngOnInit(): void {
    this.search(1);
  }

  search(pageNumber: number): void {
    this.page.set(pageNumber);
    const f = this.filters.getRawValue();
    let params = new HttpParams().set('page', pageNumber).set('pageSize', this.pageSize());
    if (f.search) params = params.set('search', f.search);
    if (f.status) params = params.set('status', f.status);
    if (f.sourceService) params = params.set('sourceService', f.sourceService);

    this.http
      .get<PagedResult<EmailSummary>>(`${environment.apiGatewayUrl}/emails`, { params })
      .subscribe((res) => {
        this.items.set(res.items);
        this.totalCount.set(res.totalCount);
      });
  }

  onPage(event: PageEvent): void {
    this.pageSize.set(event.pageSize);
    this.search(event.pageIndex + 1);
  }
}
