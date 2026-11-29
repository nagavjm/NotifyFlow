import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatTableModule } from '@angular/material/table';
import { environment } from '../../../environments/environment';

interface Employee {
  id: string;
  fullName: string;
  email: string;
  department: string;
  isActive: boolean;
  createdAtUtc: string;
}

@Component({
  selector: 'app-employees',
  standalone: true,
  imports: [ReactiveFormsModule, MatCardModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatTableModule],
  template: `
    <div class="page-container">
      <h2>Employee Management</h2>
      <mat-card style="padding: 16px; margin-bottom: 24px;">
        <form [formGroup]="form" (ngSubmit)="create()" style="display:flex; gap: 12px; flex-wrap: wrap;">
          <mat-form-field appearance="outline">
            <mat-label>Full Name</mat-label>
            <input matInput formControlName="fullName" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Email</mat-label>
            <input matInput formControlName="email" type="email" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Department</mat-label>
            <input matInput formControlName="department" />
          </mat-form-field>
          <button mat-raised-button color="primary" type="submit" [disabled]="form.invalid" style="height: 56px;">
            Create Employee
          </button>
        </form>
      </mat-card>
      <table mat-table [dataSource]="employees()" class="mat-elevation-z2 full-width">
        <ng-container matColumnDef="fullName">
          <th mat-header-cell *matHeaderCellDef>Name</th>
          <td mat-cell *matCellDef="let e">{{ e.fullName }}</td>
        </ng-container>
        <ng-container matColumnDef="email">
          <th mat-header-cell *matHeaderCellDef>Email</th>
          <td mat-cell *matCellDef="let e">{{ e.email }}</td>
        </ng-container>
        <ng-container matColumnDef="department">
          <th mat-header-cell *matHeaderCellDef>Department</th>
          <td mat-cell *matCellDef="let e">{{ e.department }}</td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns;"></tr>
      </table>
    </div>
  `
})
export class EmployeesComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);

  readonly employees = signal<Employee[]>([]);
  readonly columns = ['fullName', 'email', 'department'];

  readonly form = this.fb.nonNullable.group({
    fullName: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    department: ['', Validators.required]
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<Employee[]>(`${environment.apiGatewayUrl}/employees`).subscribe((data) => this.employees.set(data));
  }

  create(): void {
    if (this.form.invalid) return;
    this.http.post<Employee>(`${environment.apiGatewayUrl}/employees`, this.form.getRawValue()).subscribe(() => {
      this.form.reset();
      this.load();
    });
  }
}
