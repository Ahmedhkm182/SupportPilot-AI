import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, errorText, Passage } from '../core/api';
import { Icon } from '../core/icon';

interface ChatMessage { role: 'user' | 'assistant'; text: string; sources?: Passage[]; }

@Component({
  imports: [FormsModule, Icon],
  template: `
    <div class="page-header"><div><div class="eyebrow"><span class="eyebrow-line"></span> AI WORKSPACE</div>
      <h1>AI Assistant</h1><p>Ask about your knowledge base or support tickets.</p></div></div>
    <section class="panel chat-panel">
      <div class="toolbar"><span class="muted">Assistant mode</span>
        <select aria-label="Assistant mode" [ngModel]="mode()" (ngModelChange)="mode.set($event)" [disabled]="busy()">
          <option value="knowledge">Ask knowledge</option>
          <option value="agent">Support agent</option>
        </select>
        <button class="text-link push-right" [disabled]="busy()" (click)="messages.set([])">Clear chat</button>
      </div>
      <div class="chat-history" aria-live="polite">
        @if (!messages().length) {
          <div class="empty-state"><span class="empty-icon"><sp-icon name="spark" /></span><strong>How can I help?</strong>
            <p>Ask a question about your documents, or switch to Support agent for ticket questions.</p></div>
        }
        @for (m of messages(); track $index) {
          <article class="chat-message" [class.from-user]="m.role === 'user'"><small>{{ m.role === 'user' ? 'You' : 'AI Assistant' }}</small>
            <p class="prewrap">{{ m.text }}</p>
            @for (source of m.sources ?? []; track $index) {
              <div class="source"><sp-icon name="file" /><span><strong>{{ source.title }} · chunk {{ source.chunk }}</strong><br />{{ source.text }}</span></div>
            }
          </article>
        }
        @if (busy()) { <p class="muted">Assistant is working…</p> }
      </div>
      <form class="chat-compose" (ngSubmit)="send()">
        @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
        <div><input name="question" aria-label="Question" [(ngModel)]="question" maxlength="4000" placeholder="Ask a question…" />
          <button class="button primary" [disabled]="busy() || !question.trim()"><sp-icon name="send" /> Send</button></div>
      </form>
    </section>
  `,
})
export class Assistant {
  private api = inject(Api);
  mode = signal<'knowledge' | 'agent'>('knowledge');
  messages = signal<ChatMessage[]>([]);
  busy = signal(false);
  error = signal('');
  question = '';
  async send() {
    const question = this.question.trim();
    if (!question || this.busy()) return;
    this.messages.update(m => [...m, { role: 'user', text: question }]);
    this.question = ''; this.busy.set(true); this.error.set('');
    try {
      const response = await this.api.ask(question, this.mode() === 'agent');
      this.messages.update(m => [...m, { role: 'assistant', text: response.answer, sources: response.sources }]);
    } catch (e) { this.error.set(errorText(e)); }
    finally { this.busy.set(false); }
  }
}
