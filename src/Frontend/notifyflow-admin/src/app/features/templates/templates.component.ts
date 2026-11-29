import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatTableModule } from '@angular/material/table';
import { environment } from '../../../environments/environment';

interface EmailTemplate {
  id: string;
  templateCode: string;
  version: number;
  name: string;
  subjectTemplate: string;
  htmlTemplate: string;
  textTemplate?: string;
  isActive: boolean;
}

@Component({
  selector: 'app-templates',
  standalone: true,
  imports: [ReactiveFormsModule, MatCardModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatTableModule],
  template: `
    <div class="page-container">
      <h2>Email Template Management (Scriban)</h2>

      <mat-card style="padding: 16px; margin-bottom: 24px;">
        <form [formGroup]="form" (ngSubmit)="create()" style="display:flex; flex-direction:column; gap:12px;">
          <div style="display:flex; gap:12px; flex-wrap:wrap;">
            <mat-form-field appearance="outline">
              <mat-label>Template Code</mat-label>
              <input matInput formControlName="templateCode" placeholder="EMPLOYEE_WELCOME" />
            </mat-form-field>
            <mat-form-field appearance="outline">
              <mat-label>Name</mat-label>
              <input matInput formControlName="name" />
            </mat-form-field>
            <mat-form-field appearance="outline" style="flex:1; min-width:260px;">
              <mat-label>Subject Template</mat-label>
              <input matInput formControlName="subjectTemplate" />
            </mat-form-field>
          </div>
          <mat-form-field appearance="outline" class="full-width">
            <mat-label>HTML Template</mat-label>
            <textarea matInput rows="4" formControlName="htmlTemplate"></textarea>
          </mat-form-field>
          <mat-form-field appearance="outline" class="full-width">
            <mat-label>Sample JSON Data (for Preview)</mat-label>
            <input matInput formControlName="sampleJson" />
          </mat-form-field>
          <div style="display:flex; gap:12px;">
            <button mat-stroked-button type="button" (click)="preview()">Preview</button>
            <button mat-raised-button color="primary" type="submit" [disabled]="form.invalid">Save New Version</button>
          </div>
        </form>

        @if (previewHtml()) {
          <div style="margin-top:16px; padding:12px; border:1px solid #ccc; background:#fff;">
            <strong>Preview Subject:</strong> {{ previewSubject() }}
            <hr />
            <div [innerHTML]="previewHtml()"></div>
          </div>
        }
      </mat-card>

      <table mat-table [dataSource]="templates()" class="mat-elevation-z2 full-width">
        <ng-container matColumnDef="templateCode">
          <th mat-header-cell *matHeaderCellDef>Code</th>
          <td mat-cell *matCellDef="let t">{{ t.templateCode }}</td>
        </ng-container>
        <ng-container matColumnDef="version">
          <th mat-header-cell *matHeaderCellDef>Version</th>
          <td mat-cell *matCellDef="let t">v{{ t.version }}</td>
        </ng-container>
        <ng-container matColumnDef="name">
          <th mat-header-cell *matHeaderCellDef>Name</th>
          <td mat-cell *matCellDef="let t">{{ t.name }}</td>
        </ng-container>
        <ng-container matColumnDef="actions">
          <th mat-header-cell *matHeaderCellDef>Actions</th>
          <td mat-cell *matCellDef="let t">
            <button mat-button (click)="loadVersions(t.templateCode)">Versions</button>
            <button mat-button color="warn" (click)="toggleActive(t)">{{ t.isActive ? 'Deactivate' : 'Activate' }}</button>
          </td>
        </ng-container>
        <tr mat-header-row *matHeaderRowDef="columns"></tr>
        <tr mat-row *matRowDef="let row; columns: columns;"></tr>
      </table>

      @if (versions().length > 0) {
        <mat-card style="padding:16px; margin-top:16px;">
          <h3>Version History ({{ versions()[0].templateCode }})</h3>
          @for (v of versions(); track v.id) {
            <p>v{{ v.version }} — {{ v.subjectTemplate }} — <strong>{{ v.isActive ? 'Active' : 'Inactive' }}</strong>
              <button mat-button (click)="toggleActive(v)">{{ v.isActive ? 'Deactivate' : 'Activate' }}</button>
            </p>
          }
        </mat-card>
      }
    </div>
  `
})
export class TemplatesComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);

  readonly templates = signal<EmailTemplate[]>([]);
  readonly versions = signal<EmailTemplate[]>([]);
  readonly previewSubject = signal('');
  readonly previewHtml = signal('');
  readonly columns = ['templateCode', 'version', 'name', 'actions'];

  readonly form = this.fb.nonNullable.group({
    templateCode: ['', Validators.required],
    name: ['', Validators.required],
    subjectTemplate: ['Welcome {{ userName }}!', Validators.required],
    htmlTemplate: ['<h1>Hello {{ userName }}</h1>', Validators.required],
    sampleJson: ['{"userName":"Nagarajan"}']
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<EmailTemplate[]>(`${environment.apiGatewayUrl}/templates`).subscribe((res) => this.templates.set(res));
  }

  preview(): void {
    const v = this.form.getRawValue();
    let dynamicData: Record<string, unknown> = {};
    try {
      dynamicData = JSON.parse(v.sampleJson || '{}');
    } catch {
      dynamicData = {};
    }

    this.http
      .post<{ subject: string; htmlBody: string }>(`${environment.apiGatewayUrl}/templates/preview`, {
        subjectTemplate: v.subjectTemplate,
        htmlTemplate: v.htmlTemplate,
        textTemplate: null,
        dynamicData
      })
      .subscribe((res) => {
        this.previewSubject.set(res.subject);
        this.previewHtml.set(res.htmlBody);
      });
  }

  create(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    this.http
      .post<EmailTemplate>(`${environment.apiGatewayUrl}/templates`, {
        templateCode: v.templateCode,
        name: v.name,
        subjectTemplate: v.subjectTemplate,
        htmlTemplate: v.htmlTemplate,
        textTemplate: null,
        activateImmediately: true
      })
      .subscribe(() => this.load());
  }

  loadVersions(code: string): void {
    this.http.get<EmailTemplate[]>(`${environment.apiGatewayUrl}/templates/${code}/versions`).subscribe((res) => this.versions.set(res));
  }

  toggleActive(t: EmailTemplate): void {
    this.http.patch(`${environment.apiGatewayUrl}/templates/${t.id}/status`, { isActive: !t.isActive }).subscribe(() => {
      this.load();
      if (this.versions().length > 0) this.loadVersions(t.templateCode);
    });
  }
}
