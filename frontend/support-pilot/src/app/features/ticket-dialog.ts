import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { Api, errorText } from '../core/api';
import { Icon } from '../core/icon';
import { WorkspaceUi } from '../core/workspace-ui';

@Component({
  selector: 'sp-ticket-dialog',
  imports: [ReactiveFormsModule, Icon],
  template: `
    <div class="modal-backdrop" (click)="close()">
      <section class="dialog" role="dialog" aria-modal="true" aria-labelledby="dialog-title" (click)="$event.stopPropagation()">
        <div class="section-heading"><div><div class="eyebrow">TICKETS</div><h2 id="dialog-title">Create a ticket</h2></div>
          <button class="icon-button" aria-label="Close" (click)="close()"><sp-icon name="close" /></button></div>
        <p class="muted">Add the issue details to start a new support ticket.</p>
        <form [formGroup]="form" (ngSubmit)="submit()">
          <label>Customer reference<input formControlName="customerReference" maxlength="100" placeholder="e.g. C-100" /></label>
          <label>Customer name<input formControlName="customerName" maxlength="100" placeholder="Customer display name" /></label>
          <label>Subject<input autofocus formControlName="subject" maxlength="200" placeholder="e.g. Payment not received" /></label>
          <label>Description<textarea formControlName="description" maxlength="4000" rows="5" placeholder="Describe the issue"></textarea></label>
          @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
          <div class="form-actions"><button type="button" class="button secondary" (click)="close()">Cancel</button>
            <button class="button primary" [disabled]="form.invalid || busy()">{{ busy() ? 'Creating…' : 'Create ticket' }}</button></div>
        </form>
      </section>
    </div>`,
})
export class TicketDialog {
  private fb = inject(FormBuilder);
  private api = inject(Api);
  private ui = inject(WorkspaceUi);
  private router = inject(Router);
  busy = signal(false);
  error = signal('');
  form = this.fb.nonNullable.group({
    subject: ['', [Validators.required, Validators.maxLength(200)]],
    description: ['', [Validators.required, Validators.maxLength(4000)]],
    customerReference: ['', [Validators.required, Validators.maxLength(100)]],
    customerName: ['', [Validators.required, Validators.maxLength(100)]],
  });
  close() { if (!this.busy()) this.ui.ticketDialog.set(false); }
  async submit() {
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true); this.error.set('');
    try {
      const { subject, description, customerReference, customerName } = this.form.getRawValue();
      const ticket = await this.api.createTicket(subject, description, customerReference, customerName);
      this.ui.ticketDialog.set(false);
      await this.router.navigate(['/tickets', ticket.id]);
    } catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
}
