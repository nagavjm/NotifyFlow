import { Routes } from '@angular/router';
import { authGuard } from './core/guards/auth.guard';
import { roleGuard } from './core/guards/role.guard';
import { LoginComponent } from './features/auth/login.component';
import { DashboardComponent } from './features/dashboard/dashboard.component';
import { EmployeesComponent } from './features/employees/employees.component';
import { ProductsComponent } from './features/products/products.component';
import { TicketsComponent } from './features/tickets/tickets.component';
import { EmailHistoryComponent } from './features/emails/email-history.component';
import { EmailDetailsComponent } from './features/emails/email-details.component';
import { TemplatesComponent } from './features/templates/templates.component';
import { UnknownEmailsComponent } from './features/unknown/unknown-emails.component';
import { DlqComponent } from './features/dlq/dlq.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  { path: 'dashboard', component: DashboardComponent, canActivate: [authGuard] },
  { path: 'employees', component: EmployeesComponent, canActivate: [authGuard] },
  { path: 'products', component: ProductsComponent, canActivate: [authGuard] },
  { path: 'tickets', component: TicketsComponent, canActivate: [authGuard] },
  { path: 'emails', component: EmailHistoryComponent, canActivate: [authGuard] },
  { path: 'emails/:id', component: EmailDetailsComponent, canActivate: [authGuard] },
  { path: 'templates', component: TemplatesComponent, canActivate: [authGuard] },
  { path: 'unknown', component: UnknownEmailsComponent, canActivate: [roleGuard('Admin')] },
  { path: 'dlq', component: DlqComponent, canActivate: [roleGuard('Admin')] },
  { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
  { path: '**', redirectTo: 'dashboard' }
];
