import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { HubConnection, HubConnectionBuilder, HubConnectionState } from '@microsoft/signalr';

export type TicketStatus = 'Open' | 'InProgress' | 'Resolved';
export type TicketPriority = 'Low' | 'Normal' | 'High' | 'Urgent';
export const priorities: TicketPriority[] = ['Low', 'Normal', 'High', 'Urgent'];
export interface TicketHistory { id: number; type: string; detail: string; createdAt: string; }
export interface TicketMessage { id: number; ticketId: number; author: string; body: string; createdAt: string; }
export interface Ticket { id: number; subject: string; description: string; status: TicketStatus; createdAt: string; messages: TicketMessage[]; customerReference?: string | null; customerName?: string | null; assignedTo?: string | null; priority: TicketPriority; responseDueAt?: string | null; resolutionDueAt?: string | null; firstResponseAt?: string | null; resolvedAt?: string | null; history?: TicketHistory[]; }
export interface Passage { documentId: string; title: string; chunk: number; text: string; similarity: number; }
export interface Answer { answer: string; sources?: Passage[]; }
export type PolicyState = 'Draft' | 'InReview' | 'Published' | 'Superseded';
export interface PolicyVersion { id: string; documentId: string; version: number; title: string; text: string; state: PolicyState; updatedAt: string; }
export interface TicketSuggestion { category: string; priority: string; draft: string | null; rationale: string; sources: Passage[]; }
export const statuses: TicketStatus[] = ['Open', 'InProgress', 'Resolved'];
export const statusLabel = (status: string) => status === 'InProgress' ? 'In progress' : status;
export const errorText = (error: unknown) => {
  const e = error as { status?: number; error?: { error?: string; title?: string } };
  return e?.error?.error || e?.error?.title || (e?.status === 0 ? 'Service unavailable. Check that the API is running.' : 'Request failed. Please try again.');
};

@Injectable({ providedIn: 'root' })
export class Api {
  private http = inject(HttpClient);
  tickets = signal<Ticket[]>([]);
  loading = signal(false);
  error = signal('');
  supportHealthy = signal(false);
  aiHealthy = signal(false);
  live = signal(false);
  revision = signal(0);
  private hub?: HubConnection;
  private started = false;
  private workspaceActive = false;

  async initialize() {
    if (this.started) return;
    this.started = true;
    setInterval(() => void this.checkHealth(), 30000);
    await Promise.allSettled([this.checkHealth(), this.connect()]);
  }
  enterWorkspace() { this.workspaceActive = true; void this.refresh(); }
  leaveWorkspace() { this.workspaceActive = false; }
  private changed() { this.revision.update(n => n + 1); if (this.workspaceActive) void this.refresh(); }
  async checkHealth() {
    await Promise.all([
      firstValueFrom(this.http.get('/support/health')).then(() => this.supportHealthy.set(true)).catch(() => this.supportHealthy.set(false)),
      firstValueFrom(this.http.get('/ai-service/health')).then(() => this.aiHealthy.set(true)).catch(() => this.aiHealthy.set(false)),
    ]);
  }
  async refresh() {
    this.loading.set(true);
    try {
      this.tickets.set(await firstValueFrom(this.http.get<Ticket[]>('/support/api/tickets')));
      this.supportHealthy.set(true);
      this.error.set('');
    } catch (e) { this.error.set(errorText(e)); this.supportHealthy.set(false); }
    finally { this.loading.set(false); }
  }
  private async connect() {
    this.hub = new HubConnectionBuilder().withUrl('/support/hubs/tickets').withAutomaticReconnect().build();
    this.hub.on('TicketUpdated', () => this.changed());
    this.hub.onreconnecting(() => this.live.set(false));
    this.hub.onreconnected(() => { this.live.set(true); this.changed(); });
    this.hub.onclose(() => { this.live.set(false); setTimeout(() => void this.connect(), 10000); });
    try {
      await this.hub.start();
      this.live.set(true);
      if (this.error()) void this.refresh();
    }
    catch { this.live.set(false); setTimeout(() => { if (this.hub?.state === HubConnectionState.Disconnected) void this.connect(); }, 10000); }
  }
  async createTicket(subject: string, description: string, customerReference?: string, customerName?: string) {
    const ticket = await firstValueFrom(this.http.post<Ticket>('/support/api/tickets', { subject, description, customerReference, customerName }));
    if (this.workspaceActive) await this.refresh();
    return ticket;
  }
  customerTickets(reference: string) {
    return firstValueFrom(this.http.get<Ticket[]>('/support/api/tickets', { params: { customerReference: reference } }));
  }
  ticket(id: number) { return firstValueFrom(this.http.get<Ticket>(`/support/api/tickets/${id}`)); }
  async changeStatus(id: number, status: TicketStatus) {
    await firstValueFrom(this.http.patch(`/support/api/tickets/${id}/status`, { status }));
    if (this.workspaceActive) await this.refresh();
  }
  async assign(id: number, agent: string) {
    await firstValueFrom(this.http.patch(`/support/api/tickets/${id}/assignment`, { agent }));
    if (this.workspaceActive) await this.refresh();
  }
  async setPriority(id: number, priority: TicketPriority) {
    await firstValueFrom(this.http.patch(`/support/api/tickets/${id}/priority`, { priority }));
    if (this.workspaceActive) await this.refresh();
  }
  async setCustomer(id: number, reference: string, name: string) {
    await firstValueFrom(this.http.patch(`/support/api/tickets/${id}/customer`, { reference, name }));
    if (this.workspaceActive) await this.refresh();
  }
  async reopen(id: number) {
    await firstValueFrom(this.http.post(`/support/api/tickets/${id}/reopen`, {}));
    if (this.workspaceActive) await this.refresh();
  }
  async addMessage(id: number, author: string, body: string, sender: 'Agent' | 'Customer' = 'Agent') {
    await firstValueFrom(this.http.post(`/support/api/tickets/${id}/messages`, { author, body, sender }));
    if (this.workspaceActive) await this.refresh();
  }
  ask(question: string, agent: boolean) {
    return firstValueFrom(this.http.post<Answer>(`/ai-service/api/ai/${agent ? 'agent' : 'ask'}`, { question }));
  }
  policies() { return firstValueFrom(this.http.get<PolicyVersion[]>('/ai-service/api/knowledge/documents')); }
  createPolicy(title: string, text: string, documentId?: string) {
    const path = '/ai-service/api/knowledge/documents' + (documentId ? '/' + documentId + '/versions' : '');
    return firstValueFrom(this.http.post<PolicyVersion>(path, { title, text }));
  }
  editPolicy(id: string, title: string, text: string) {
    return firstValueFrom(this.http.put('/ai-service/api/knowledge/versions/' + id, { title, text }));
  }
  movePolicy(id: string, action: 'submit' | 'return' | 'publish') {
    return firstValueFrom(this.http.post('/ai-service/api/knowledge/versions/' + id + '/' + action, {}));
  }
  suggestTicket(id: number) {
    return firstValueFrom(this.http.post<TicketSuggestion>('/ai-service/api/ai/tickets/' + id + '/suggestion', {}));
  }
}
