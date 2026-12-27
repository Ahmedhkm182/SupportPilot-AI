import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, statuses, statusLabel } from '../core/api';
import { Icon } from '../core/icon';
import { WorkspaceUi } from '../core/workspace-ui';
import { TicketTable } from './ticket-table';

@Component({
  imports: [FormsModule, Icon, TicketTable],
  template: `
    <div class="page-header"><div><div class="eyebrow"><span class="eyebrow-line"></span> WORKSPACE</div>
      <h1>Tickets</h1><p>Browse and manage support requests.</p></div>
      <button class="button primary" (click)="ui.ticketDialog.set(true)"><sp-icon name="plus" /> New ticket</button></div>
    <section class="panel">
      <div class="toolbar">
        <label class="search-box"><sp-icon name="search" /><input aria-label="Search tickets" placeholder="Search by subject or ID" [ngModel]="query()" (ngModelChange)="query.set($event)" /></label>
        <select aria-label="Filter by status" [ngModel]="filter()" (ngModelChange)="filter.set($event)">
          <option value="">All statuses</option>
          @for (s of statuses; track s) { <option [value]="s">{{ label(s) }}</option> }
        </select>
      </div>
      @if (api.error()) { <div class="inline-error">{{ api.error() }} <button class="text-link" (click)="api.refresh()">Retry</button></div> }
      @else if (api.loading()) { <div class="empty-state">Loading tickets…</div> }
      @else { <sp-ticket-table [tickets]="filtered()" /> }
    </section>
  `,
})
export class Tickets {
  readonly api = inject(Api);
  readonly ui = inject(WorkspaceUi);
  readonly query = signal('');
  readonly filter = signal('');
  readonly statuses = statuses;
  readonly label = statusLabel;
  readonly filtered = computed(() => {
    const q = this.query().trim().toLowerCase();
    return this.api.tickets().filter(t => (!this.filter() || t.status === this.filter()) &&
      (!q || t.subject.toLowerCase().includes(q) || String(t.id).includes(q.replace(/^#/, ''))));
  });
}
