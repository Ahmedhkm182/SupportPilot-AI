import { Routes } from '@angular/router';
import { WorkspaceLayout } from './workspace-layout';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  { path: 'portal', loadComponent: () => import('./features/portal').then(m => m.Portal) },
  { path: 'portal/new', loadComponent: () => import('./features/portal').then(m => m.Portal), data: { page: 'new' } },
  { path: 'portal/help', loadComponent: () => import('./features/portal').then(m => m.Portal), data: { page: 'help' } },
  { path: 'portal/tickets/:id', loadComponent: () => import('./features/portal').then(m => m.Portal), data: { page: 'detail' } },
  { path: '', component: WorkspaceLayout, children: [
    { path: 'dashboard', loadComponent: () => import('./features/dashboard').then(m => m.Dashboard) },
    { path: 'tickets', loadComponent: () => import('./features/tickets').then(m => m.Tickets) },
    { path: 'tickets/:id', loadComponent: () => import('./features/ticket-details').then(m => m.TicketDetails) },
    { path: 'assistant', loadComponent: () => import('./features/assistant').then(m => m.Assistant) },
    { path: 'knowledge', loadComponent: () => import('./features/knowledge').then(m => m.Knowledge) },
  ] },
  { path: '**', redirectTo: 'dashboard' },
];
