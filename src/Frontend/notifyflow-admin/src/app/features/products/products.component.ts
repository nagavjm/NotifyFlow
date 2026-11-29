import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatTableModule } from '@angular/material/table';
import { environment } from '../../../environments/environment';

interface Product {
  id: string;
  name: string;
  sku: string;
  price: number;
  ownerEmail: string;
}

@Component({
  selector: 'app-products',
  standalone: true,
  imports: [ReactiveFormsModule, MatCardModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatTableModule],
  template: `
    <div class="page-container">
      <h2>Product Management</h2>
      <mat-card style="padding: 16px; margin-bottom: 24px;">
        <form [formGroup]="form" (ngSubmit)="create()" style="display:flex; gap: 12px; flex-wrap: wrap;">
          <mat-form-field appearance="outline">
            <mat-label>Name</mat-label>
            <input matInput formControlName="name" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>SKU</mat-label>
            <input matInput formControlName="sku" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Price</mat-label>
            <input matInput formControlName="price" type="number" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Owner Email</mat-label>
            <input matInput formControlName="ownerEmail" type="email" />
          </mat-form-field>
          <button mat-raised-button color="primary" type="submit" [disabled]="form.invalid" style="height: 56px;">
            Create Product
          </button>
        </form>
      </mat-card>
      <table mat-table [dataSource]="products()" class="mat-elevation-z2 full-width">
        <ng-container matColumnDef="name">
          <th mat-header-cell *matHeaderCellDef>Name</th>
          <td mat-cell *matCellDef="let p">{{ p.name }}</td>
        </ng-container>
        <ng-container matColumnDef="sku">
          <th mat-header-cell *matHeaderCellDef>SKU</th>
          <td mat-cell *matCellDef="let p">{{ p.sku }}</td>
        </ng-container>
        <ng-container matColumnDef="price">
          <th mat-header-cell *matHeaderCellDef>Price</th>
          <td mat-cell *matCellDef="let p">{{ p.price }}</td>
        </ng-container>
        <ng-container matColumnDef="ownerEmail">
          <th mat-header-cell *matHeaderCellDef>Owner Email</th>
          <td mat-cell *matCellDef="let p">{{ p.ownerEmail }}</td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns;"></tr>
      </table>
    </div>
  `
})
export class ProductsComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);

  readonly products = signal<Product[]>([]);
  readonly columns = ['name', 'sku', 'price', 'ownerEmail'];

  readonly form = this.fb.nonNullable.group({
    name: ['', Validators.required],
    sku: ['', Validators.required],
    price: [0, [Validators.required, Validators.min(0)]],
    ownerEmail: ['', [Validators.required, Validators.email]]
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<Product[]>(`${environment.apiGatewayUrl}/products`).subscribe((data) => this.products.set(data));
  }

  create(): void {
    if (this.form.invalid) return;
    this.http.post<Product>(`${environment.apiGatewayUrl}/products`, this.form.getRawValue()).subscribe(() => {
      this.form.reset({ price: 0 });
      this.load();
    });
  }
}
