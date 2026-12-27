import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { Api, errorText, PolicyVersion } from '../core/api';
import { Icon } from '../core/icon';

@Component({
  imports: [ReactiveFormsModule, DatePipe, Icon],
  template: `
    <div class="page-header"><div><div class="eyebrow"><span class="eyebrow-line"></span> AI WORKSPACE</div>
      <h1>Knowledge Base</h1><p>Prepare, review and publish policy versions for the assistant.</p></div>
      <button class="button primary" [disabled]="busy()" (click)="newDraft()"><sp-icon name="plus" /> New policy</button>
    </div>
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    @if (notice()) { <p class="success" role="status">{{ notice() }}</p> }
    @if (editing()) {
      <section class="panel padded knowledge-form">
        <h2>{{ editingId ? 'Edit draft' : 'Create draft' }}</h2>
        <form [formGroup]="form" (ngSubmit)="save()">
          <label>Policy title<input formControlName="title" maxlength="200" /></label>
          <label>Policy text<textarea formControlName="text" maxlength="100000" rows="10"></textarea></label>
          <div class="form-actions">
            <button type="button" class="button secondary" [disabled]="busy()" (click)="editing.set(false)">Cancel</button>
            <button class="button primary" [disabled]="form.invalid || busy()">Save draft</button>
          </div>
        </form>
      </section>
    }
    <section class="panel padded policy-list">
      <h2>Policy versions</h2>
      <p class="muted">Only published versions are used for retrieval. The current publication stays available while a revision is in review.</p>
      @if (loading()) { <p class="muted">Loading policies…</p> }
      @for (p of policies(); track p.id) {
        <article class="policy-row">
          <div class="section-heading"><strong>{{ p.title }} · v{{ p.version }}</strong><span class="policy-state">{{ p.state }}</span></div>
          <small class="muted">Updated {{ p.updatedAt | date:'medium' }}</small>
          <details><summary>View text</summary><p class="prewrap">{{ p.text }}</p></details>
          <div class="policy-actions">
            @if (p.state === 'Draft') {
              <button class="button secondary" [disabled]="busy()" (click)="edit(p)">Edit</button>
              <button class="button primary" [disabled]="busy()" (click)="move(p, 'submit')">Submit for review</button>
            }
            @if (p.state === 'InReview') {
              <button class="button secondary" [disabled]="busy()" (click)="move(p, 'return')">Return to draft</button>
              <button class="button primary" [disabled]="busy()" (click)="move(p, 'publish')">Publish</button>
            }
            @if (p.state === 'Published' && !hasPending(p.documentId)) {
              <button class="button secondary" [disabled]="busy()" (click)="revise(p)">Create next version</button>
            }
          </div>
        </article>
      } @empty { @if (!loading()) { <p class="muted">No policies yet.</p> } }
    </section>
  `,
})
export class Knowledge {
  private api = inject(Api);
  private fb = inject(FormBuilder);
  readonly form = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    text: ['', [Validators.required, Validators.maxLength(100000)]],
  });
  policies = signal<PolicyVersion[]>([]);
  editing = signal(false);
  busy = signal(false);
  loading = signal(false);
  error = signal('');
  notice = signal('');
  editingId: string | null = null;
  ngOnInit() { void this.load(); }
  private async load() {
    this.loading.set(true);
    try { this.policies.set(await this.api.policies()); }
    catch (e) { this.error.set(errorText(e)); }
    finally { this.loading.set(false); }
  }
  hasPending(doc: string) {
    return this.policies().some(p => p.documentId === doc && (p.state === 'Draft' || p.state === 'InReview'));
  }
  newDraft() {
    this.editingId = null; this.form.reset(); this.editing.set(true); this.clearMessages();
  }
  edit(p: PolicyVersion) {
    this.editingId = p.id; this.form.setValue({ title: p.title, text: p.text });
    this.editing.set(true); this.clearMessages();
  }
  private clearMessages() { this.error.set(''); this.notice.set(''); }
  async save() {
    if (this.form.invalid || this.busy()) return;
    const { title, text } = this.form.getRawValue();
    await this.run(async () => {
      if (this.editingId) await this.api.editPolicy(this.editingId, title, text);
      else await this.api.createPolicy(title, text);
      this.editing.set(false); this.notice.set('Draft saved.');
    });
  }
  async revise(p: PolicyVersion) {
    await this.run(async () => { await this.api.createPolicy(p.title, p.text, p.documentId); this.notice.set('New draft version created.'); });
  }
  async move(p: PolicyVersion, action: 'submit' | 'return' | 'publish') {
    await this.run(async () => {
      await this.api.movePolicy(p.id, action);
      this.notice.set(action === 'publish' ? 'Published and indexed.' : action === 'submit' ? 'Submitted for review.' : 'Returned to draft.');
    });
  }
  private async run(action: () => Promise<void>) {
    if (this.busy()) return;
    this.busy.set(true); this.clearMessages();
    try { await action(); await this.load(); }
    catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
}
