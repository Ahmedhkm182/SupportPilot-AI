import { DatePipe } from '@angular/common';
import { Component, DestroyRef, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Api, errorText, priorities, statusLabel, Ticket, TicketPriority, TicketStatus, TicketSuggestion } from '../core/api';
import { createSlaClock, slaState } from '../core/sla';
import { Icon } from '../core/icon';

@Component({
  imports: [DatePipe, FormsModule, RouterLink, Icon],
  template: `
    <a class="back-link" routerLink="/tickets"><sp-icon name="back" /> All tickets</a>
    @if (error()) { <div class="inline-error" role="alert">{{ error() }}</div> }
    @if (ticket(); as t) {
      <div class="page-header"><div><div class="eyebrow"><span class="eyebrow-line"></span> TICKET #{{ t.id }}</div>
        <h1>{{ t.subject }}</h1><p>Created {{ t.createdAt | date:'medium' }}</p></div></div>
      <section class="panel padded sla-panel">
        <div class="section-heading"><h2>Service levels</h2>
          <label>Priority<select aria-label="Ticket priority" [ngModel]="t.priority" [disabled]="busy()" (ngModelChange)="changePriority($event)">
            @for (p of priorities; track p) { <option [value]="p">{{ p }}</option> }
          </select></label>
        </div>
        <div class="sla-grid">
          <div><strong>First response</strong><span class="sla-state" [class.breached]="state(t, 'response') === 'Breached'" [class.soon]="state(t, 'response') === 'Due soon'">{{ state(t, 'response') }}</span>
            @if (t.responseDueAt) { <small>Due {{ t.responseDueAt | date:'medium' }}</small> }</div>
          <div><strong>Resolution</strong><span class="sla-state" [class.breached]="state(t, 'resolution') === 'Breached'" [class.soon]="state(t, 'resolution') === 'Due soon'">{{ state(t, 'resolution') }}</span>
            @if (t.resolutionDueAt) { <small>Due {{ t.resolutionDueAt | date:'medium' }}</small> }</div>
        </div>
      </section>
      <section class="panel padded suggestion-panel">
        <div class="section-heading"><div><h2>AI response suggestion</h2><p class="muted">Review a draft based on published policies before replying.</p></div>
          <button class="button secondary" [disabled]="suggesting()" (click)="suggest()"><sp-icon name="spark" /> {{ suggesting() ? 'Generating…' : 'Generate suggestion' }}</button>
        </div>
        @if (suggestionError()) { <p class="error" role="alert">{{ suggestionError() }}</p> }
        @if (suggestion(); as s) {
          <p><strong>Suggested category</strong> {{ s.category }} · <strong>Priority</strong> {{ s.priority }}</p>
          <p class="muted">{{ s.rationale }}</p>
          @if (s.draft) {
            <p class="prewrap suggestion-draft">{{ s.draft }}</p>
            <button class="button secondary" (click)="useDraft(s.draft)">{{ body ? 'Replace reply with draft' : 'Use draft in reply' }}</button>
          }
          @for (source of s.sources; track $index) {
            <details class="suggestion-source"><summary>{{ source.title }} · chunk {{ source.chunk }}</summary><p class="prewrap">{{ source.text }}</p></details>
          }
        }
      </section>
      <div class="detail-grid">
        <section class="panel padded"><h2>Issue details</h2><p class="prewrap">{{ t.description }}</p>
          <hr /><h2>Conversation</h2>
          @for (message of t.messages; track message.id) {
            <article class="message"><strong>{{ message.author }}</strong><small>{{ message.createdAt | date:'medium' }}</small><p class="prewrap">{{ message.body }}</p></article>
          } @empty { <p class="muted">No messages yet.</p> }
          <form (ngSubmit)="send()">
            <label>Author<input name="author" [(ngModel)]="author" required maxlength="100" placeholder="Your name" /></label>
            <label>Message<textarea name="body" [(ngModel)]="body" required maxlength="4000" rows="4" placeholder="Write a message"></textarea></label>
            <button class="button primary" [disabled]="busy() || !author.trim() || !body.trim()">Add message</button>
          </form>
        </section>
        <section class="panel padded"><h2>Ticket status</h2><p class="muted">Update the current workflow stage.</p>
          <select aria-label="Ticket status" [ngModel]="t.status" [disabled]="busy()" (ngModelChange)="change($event)">
            @for (s of transitions(t.status); track s) { <option [value]="s">{{ label(s) }}</option> }
          </select>
          <hr /><h2>Assignment</h2>
          <form (ngSubmit)="assign()">
            <label>Agent name<input name="agent" [(ngModel)]="agent" maxlength="100" placeholder="Unassigned" /></label>
            <button class="button secondary" [disabled]="busy()">Save assignment</button>
          </form>
          <hr /><h2>Customer</h2>
          <form (ngSubmit)="saveCustomer()">
            <label>Reference<input name="reference" [(ngModel)]="reference" required maxlength="100" /></label>
            <label>Name<input name="customerName" [(ngModel)]="customerName" required maxlength="100" /></label>
            <button class="button secondary" [disabled]="busy() || !reference.trim() || !customerName.trim()">Link customer</button>
          </form>
        </section>
      </div>
      <section class="panel padded history-panel"><h2>Ticket history</h2>
        @for (entry of t.history ?? []; track entry.id) {
          <div class="history-entry"><span>{{ entry.detail }}</span><small>{{ entry.createdAt | date:'medium' }}</small></div>
        } @empty { <p class="muted">No recorded changes yet.</p> }
      </section>
    } @else if (!error()) { <div class="empty-state">Loading ticket…</div> }
  `,
})
export class TicketDetails {
  private api = inject(Api);
  private route = inject(ActivatedRoute);
  private destroy = inject(DestroyRef);
  private id = signal(0);
  private request = 0;
  ticket = signal<Ticket | null>(null);
  error = signal('');
  busy = signal(false);
  readonly priorities = priorities;
  private readonly now = createSlaClock();
  state(t: Ticket, kind: 'response' | 'resolution') { return slaState(t, kind, this.now()); }
  suggesting = signal(false);
  suggestion = signal<TicketSuggestion | null>(null);
  suggestionError = signal('');
  label = statusLabel;
  author = '';
  body = '';
  agent = '';
  reference = '';
  customerName = '';
  transitions(status: TicketStatus): TicketStatus[] {
    const next: Record<TicketStatus, TicketStatus> = { Open: 'InProgress', InProgress: 'Resolved', Resolved: 'Open' };
    return [status, next[status]];
  }
  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroy)).subscribe(p => {
      this.id.set(Number(p.get('id'))); this.suggestion.set(null); this.suggestionError.set('');
    });
    effect(() => {
      const id = this.id();
      this.api.tickets();
      if (id > 0) void this.load(id);
      else this.error.set('Invalid ticket ID.');
    });
  }
  async suggest() {
    if (this.suggesting()) return;
    const id = this.id();
    this.suggesting.set(true); this.suggestion.set(null); this.suggestionError.set('');
    try { const result = await this.api.suggestTicket(id); if (this.id() === id) this.suggestion.set(result); }
    catch (e) { if (this.id() === id) this.suggestionError.set(errorText(e)); }
    finally { this.suggesting.set(false); }
  }
  useDraft(draft: string) { this.body = draft; }
  private async load(id: number) {
    const request = ++this.request;
    try {
      const t = await this.api.ticket(id);
      if (request === this.request) {
        this.ticket.set(t); this.error.set('');
        this.agent = t.assignedTo ?? ''; this.reference = t.customerReference ?? ''; this.customerName = t.customerName ?? '';
      }
    } catch (e) { if (request === this.request) { this.ticket.set(null); this.error.set(errorText(e)); } }
  }
  async change(status: TicketStatus) {
    this.busy.set(true);
    try { await this.api.changeStatus(this.id(), status); await this.load(this.id()); }
    catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
  async changePriority(priority: TicketPriority) {
    if (priority === this.ticket()?.priority) return;
    this.busy.set(true);
    try { await this.api.setPriority(this.id(), priority); await this.load(this.id()); }
    catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
  async send() {
    if (!this.author.trim() || !this.body.trim()) return;
    this.busy.set(true);
    try { await this.api.addMessage(this.id(), this.author, this.body); this.body = ''; await this.load(this.id()); }
    catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
  async assign() {
    this.busy.set(true);
    try { await this.api.assign(this.id(), this.agent); await this.load(this.id()); }
    catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
  async saveCustomer() {
    this.busy.set(true);
    try { await this.api.setCustomer(this.id(), this.reference, this.customerName); await this.load(this.id()); }
    catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
}
