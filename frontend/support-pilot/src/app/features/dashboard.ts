import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../core/api';
import { createSlaClock, slaState } from '../core/sla';
import { Icon } from '../core/icon';
import { WorkspaceUi } from '../core/workspace-ui';
import { TicketTable } from './ticket-table';

@Component({
  imports: [DatePipe, RouterLink, Icon, TicketTable],
  template: `
    <div class="page-header">
      <div><div class="eyebrow"><span class="eyebrow-line"></span> WORKSPACE OVERVIEW</div>
        <h1>Support overview</h1><p>Monitor your tickets and keep your support workspace moving.</p></div>
      <button class="button primary" (click)="ui.ticketDialog.set(true)"><sp-icon name="plus" /> New ticket</button>
    </div>
    <div class="metrics">
      @for (metric of metrics(); track metric.label) {
        <article class="metric-card">
          <div class="metric-top"><span class="metric-icon" [class]="'metric-icon ' + metric.color"><sp-icon [name]="metric.icon" /></span>
            <span class="metric-caption">{{ metric.caption }}</span></div>
          <div class="metric-value">{{ api.loading() || api.error() ? '—' : metric.value }}</div>
          <div class="metric-label">{{ metric.label }}</div>
        </article>
      }
    </div>
    <section class="panel padded sla-panel">
      <div class="section-heading"><div><div class="eyebrow">SERVICE LEVELS</div><h2>SLA overview</h2></div></div>
      @if (api.loading() || api.error()) { <p class="muted">SLA data unavailable.</p> }
      @else {
        <div class="sla-grid">
          <div><strong>{{ slaCounts().breached }}</strong><span class="sla-state breached">Active breaches</span></div>
          <div><strong>{{ slaCounts().soon }}</strong><span class="sla-state soon">Due soon</span></div>
          <div><strong>{{ slaCounts().untracked }}</strong><span class="sla-state">Not tracked</span></div>
        </div>
      }
    </section>
    <section class="ai-banner">
      <div class="banner-art" aria-hidden="true">
        <svg viewBox="0 0 340 180" fill="none">
          <g stroke="#aabaff" stroke-opacity=".42">
            <ellipse cx="195" cy="91" rx="121" ry="40" transform="rotate(-18 195 91)"/>
            <ellipse cx="195" cy="91" rx="91" ry="63" transform="rotate(28 195 91)"/>
            <ellipse cx="195" cy="91" rx="65" ry="78" transform="rotate(39 195 91)"/>
            <circle cx="195" cy="91" r="43"/><circle cx="195" cy="91" r="30"/>
          </g>
          <circle cx="98" cy="104" r="5" fill="#bccbff"/><circle cx="260" cy="43" r="4" fill="#d5baff"/>
          <circle cx="238" cy="135" r="3" fill="#d5baff"/>
          <path d="M195 62l6 22 22 7-22 6-6 23-7-23-22-6 22-7z" fill="#e1e7ff"/>
        </svg>
      </div>
      <div class="banner-content"><span class="banner-kicker"><sp-icon name="spark" /> AI WORKSPACE</span>
        <h2>Your support copilot</h2><p>Ask questions about tickets and knowledge in one place.</p>
        <a class="banner-link" routerLink="/assistant">Open AI Assistant <sp-icon name="arrow" /></a>
      </div>
    </section>
    <section class="panel recent-panel">
      <div class="section-heading panel-heading"><div><div class="eyebrow">TICKET ACTIVITY</div><h2>Recent tickets</h2></div>
        <a class="text-link" routerLink="/tickets">View all <sp-icon name="arrow" /></a></div>
      @if (api.error()) {
        <div class="inline-error"><span>{{ api.error() }}</span><button class="text-link" (click)="api.refresh()">Retry</button></div>
      } @else if (api.loading()) { <div class="empty-state">Loading tickets…</div> }
      @else { <sp-ticket-table [tickets]="recent()" /> }
    </section>
    <div class="page-foot"><span>SupportPilot workspace</span><span>{{ today | date:'EEE, MMM d, y' }}</span></div>
  `,
})
export class Dashboard {
  readonly api = inject(Api);
  readonly ui = inject(WorkspaceUi);
  readonly today = new Date();
  private readonly now = createSlaClock();
  readonly slaCounts = computed(() => {
    const now = this.now();
    let breached = 0, soon = 0, untracked = 0;
    for (const t of this.api.tickets()) {
      if (!t.responseDueAt || !t.resolutionDueAt) { untracked++; continue; }
      if (t.status === 'Resolved') continue;
      const states = [slaState(t, 'response', now), slaState(t, 'resolution', now)];
      if (states.includes('Breached')) breached++;
      else if (states.includes('Due soon')) soon++;
    }
    return { breached, soon, untracked };
  });
  readonly recent = computed(() => this.api.tickets().slice(0, 5));
  readonly metrics = computed(() => {
    const tickets = this.api.tickets();
    return [
      { label: 'Total tickets', value: tickets.length, icon: 'tickets', color: 'indigo', caption: 'All tickets' },
      { label: 'Open', value: tickets.filter(t => t.status === 'Open').length, icon: 'inbox', color: 'blue', caption: 'Awaiting action' },
      { label: 'In progress', value: tickets.filter(t => t.status === 'InProgress').length, icon: 'clock', color: 'amber', caption: 'Being handled' },
      { label: 'Resolved', value: tickets.filter(t => t.status === 'Resolved').length, icon: 'check', color: 'green', caption: 'Completed' },
    ];
  });
}
