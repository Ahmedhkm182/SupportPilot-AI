import { DatePipe } from '@angular/common';
import { Component, DestroyRef, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { combineLatest } from 'rxjs';
import { Api, Answer, errorText, statusLabel, Ticket } from '../core/api';
import { Icon } from '../core/icon';
import { PortalProfile } from '../core/portal-profile';

@Component({
  imports: [DatePipe, FormsModule, RouterLink, RouterLinkActive, Icon],
  styleUrl: './portal.scss',
  template: `
    <div class="portal-shell">
      <header class="portal-header">
        <a class="portal-brand" routerLink="/portal"><span class="brand-mark"><sp-icon name="brand" /></span><span>SupportPilot <b>AI</b><small>Customer portal</small></span></a>
        <nav aria-label="Customer navigation">
          <a routerLink="/portal" [routerLinkActiveOptions]="{ exact: true }" routerLinkActive="selected">My tickets</a>
          <a routerLink="/portal/help" routerLinkActive="selected">Help assistant</a>
        </nav>
        <a class="workspace-return" routerLink="/dashboard"><sp-icon name="back" /> Support dashboard</a>
      </header>
      <main class="portal-content">
        <div class="profile-strip">
          <span><strong>{{ profile.identity().name }}</strong> · {{ profile.identity().reference }} <small>Demo profile</small></span>
          <button class="text-link" (click)="editingProfile = !editingProfile">Change profile</button>
        </div>
        @if (editingProfile) {
          <form class="panel padded profile-form" (ngSubmit)="saveProfile()">
            <p class="muted">Choose a demo customer reference to view their tickets.</p>
            <label>Customer reference<input name="profileReference" [(ngModel)]="profileReference" required maxlength="100" /></label>
            <label>Display name<input name="profileName" [(ngModel)]="profileName" required maxlength="100" /></label>
            <button class="button primary" [disabled]="!profileReference.trim() || !profileName.trim()">Save profile</button>
          </form>
        }
        @if (error()) { <div class="inline-error" role="alert">{{ error() }}</div> }
        @if (page() === 'home') {
          <div class="page-header"><div><div class="eyebrow"><span class="eyebrow-line"></span> CUSTOMER PORTAL</div>
            <h1>My tickets</h1><p>Track your requests and continue the conversation with support.</p></div>
            <a class="button primary" routerLink="/portal/new"><sp-icon name="plus" /> New request</a></div>
          <section class="panel">
            @if (loading()) { <div class="empty-state">Loading your tickets…</div> }
            @else {
              @for (t of tickets(); track t.id) {
                <a class="portal-ticket" [routerLink]="['/portal/tickets', t.id]">
                  <span><small>#{{ t.id }}</small><strong>{{ t.subject }}</strong><small>{{ t.createdAt | date:'MMM d, y' }}</small></span>
                  <span class="badge" [class.open]="t.status === 'Open'" [class.progress]="t.status === 'InProgress'" [class.resolved]="t.status === 'Resolved'"><i></i>{{ label(t.status) }}</span>
                </a>
              } @empty {
                <div class="empty-state"><span class="empty-icon"><sp-icon name="inbox" /></span><strong>No requests yet</strong><p>Create a request to start a conversation with support.</p></div>
              }
            }
          </section>
        } @else if (page() === 'new') {
          <a class="back-link" routerLink="/portal"><sp-icon name="back" /> My tickets</a>
          <div class="page-header"><div><div class="eyebrow">CUSTOMER PORTAL</div><h1>New support request</h1><p>Describe your issue and our team can follow up here.</p></div></div>
          <form class="panel padded request-form" (ngSubmit)="create()">
            <label>Subject<input name="subject" [(ngModel)]="subject" required maxlength="200" placeholder="Briefly describe the issue" /></label>
            <label>Description<textarea name="description" [(ngModel)]="description" required maxlength="4000" rows="7" placeholder="Add the details support needs to understand your request"></textarea></label>
            <button class="button primary" [disabled]="busy() || !subject.trim() || !description.trim()">Submit request</button>
          </form>
        } @else if (page() === 'detail') {
          <a class="back-link" routerLink="/portal"><sp-icon name="back" /> My tickets</a>
          @if (ticket(); as t) {
            <div class="page-header"><div><div class="eyebrow">REQUEST #{{ t.id }}</div><h1>{{ t.subject }}</h1><p>Created {{ t.createdAt | date:'medium' }}</p></div>
              <span class="badge" [class.open]="t.status === 'Open'" [class.progress]="t.status === 'InProgress'" [class.resolved]="t.status === 'Resolved'"><i></i>{{ label(t.status) }}</span></div>
            <section class="panel padded request-form"><h2>Request details</h2><p class="prewrap">{{ t.description }}</p><hr /><h2>Conversation</h2>
              @for (message of t.messages; track message.id) {
                <article class="message"><strong>{{ message.author }}</strong><small>{{ message.createdAt | date:'medium' }}</small><p class="prewrap">{{ message.body }}</p></article>
              } @empty { <p class="muted">No replies yet.</p> }
              @if (t.status === 'Resolved') {
                <p class="muted">This request is resolved. Reopen it if you still need help.</p>
                <button class="button secondary" [disabled]="busy()" (click)="reopen()">Reopen request</button>
              } @else {
                <form (ngSubmit)="reply()"><label>Your reply<textarea name="reply" [(ngModel)]="body" required maxlength="4000" rows="4"></textarea></label>
                  <button class="button primary" [disabled]="busy() || !body.trim()">Send reply</button></form>
              }
            </section>
          } @else if (loading()) { <div class="empty-state">Loading request…</div> }
        } @else if (page() === 'help') {
          <div class="page-header"><div><div class="eyebrow">CUSTOMER PORTAL</div><h1>Help assistant</h1><p>Ask a question about support knowledge.</p></div></div>
          <section class="panel padded request-form">
            @if (answer(); as a) {
              <p class="prewrap">{{ a.answer }}</p>
              @for (source of a.sources ?? []; track $index) {
                <div class="source"><sp-icon name="file" /><span><strong>{{ source.title }}</strong><br />{{ source.text }}</span></div>
              }
            }
            <form (ngSubmit)="ask()"><label>Your question<input name="question" [(ngModel)]="question" required maxlength="4000" /></label>
              <button class="button primary" [disabled]="busy() || !question.trim()">Ask assistant</button></form>
          </section>
        }
      </main>
    </div>
  `,
})
export class Portal {
  readonly profile = inject(PortalProfile);
  private api = inject(Api);
  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private destroy = inject(DestroyRef);
  readonly page = signal('home');
  private id = signal(0);
  private request = 0;
  readonly tickets = signal<Ticket[]>([]);
  readonly ticket = signal<Ticket | null>(null);
  readonly answer = signal<Answer | null>(null);
  readonly loading = signal(false);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly label = statusLabel;
  editingProfile = false;
  profileReference = this.profile.identity().reference;
  profileName = this.profile.identity().name;
  subject = '';
  description = '';
  body = '';
  question = '';

  constructor() {
    combineLatest([this.route.data, this.route.paramMap]).pipe(takeUntilDestroyed(this.destroy)).subscribe(([data, params]) => {
      this.page.set(data['page'] ?? 'home');
      this.id.set(Number(params.get('id') ?? 0));
      this.error.set('');
    });
    effect(() => {
      const page = this.page(), id = this.id(), reference = this.profile.identity().reference;
      this.api.revision();
      const request = ++this.request;
      if (page === 'home' || page === 'detail') void this.load(page, id, reference, request);
    });
  }
  private async load(page: string, id: number, reference: string, request: number) {
    this.loading.set(true);
    try {
      if (page === 'home') {
        const tickets = await this.api.customerTickets(reference);
        if (request === this.request) this.tickets.set(tickets);
      } else {
        this.ticket.set(null);
        if (!id) throw new Error('Invalid request.');
        const ticket = await this.api.ticket(id);
        if (request === this.request) {
          if (ticket.customerReference !== reference) this.error.set('Request not found for this demo profile.');
          else this.ticket.set(ticket);
        }
      }
      if (request === this.request && (page === 'home' || this.ticket())) this.error.set('');
    } catch (e) { if (request === this.request) this.error.set(errorText(e)); }
    finally { if (request === this.request) this.loading.set(false); }
  }
  saveProfile() {
    if (!this.profileReference.trim() || !this.profileName.trim()) return;
    this.profile.save(this.profileReference, this.profileName);
    this.editingProfile = false;
    this.answer.set(null);
    void this.router.navigate(['/portal']);
  }
  async create() {
    if (!this.subject.trim() || !this.description.trim() || this.busy()) return;
    this.busy.set(true); this.error.set('');
    try {
      const p = this.profile.identity();
      const ticket = await this.api.createTicket(this.subject, this.description, p.reference, p.name);
      this.subject = ''; this.description = '';
      await this.router.navigate(['/portal/tickets', ticket.id]);
    } catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
  async reply() {
    if (!this.body.trim() || !this.ticket() || this.busy()) return;
    this.busy.set(true); this.error.set('');
    try {
      await this.api.addMessage(this.id(), this.profile.identity().name, this.body, 'Customer');
      this.body = '';
      this.api.revision.update(n => n + 1);
    } catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
  async reopen() {
    this.busy.set(true); this.error.set('');
    try { await this.api.reopen(this.id()); this.api.revision.update(n => n + 1); }
    catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
  async ask() {
    if (!this.question.trim() || this.busy()) return;
    this.busy.set(true); this.error.set(''); this.answer.set(null);
    try { this.answer.set(await this.api.ask(this.question, false)); }
    catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
}
