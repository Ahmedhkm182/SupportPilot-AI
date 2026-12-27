import { DestroyRef, inject, signal } from '@angular/core';
import { Ticket } from './api';

export type SlaState = 'Not tracked' | 'On track' | 'Due soon' | 'Breached' | 'Met' | 'Completed late' | 'No response';

export function createSlaClock() {
  const now = signal(Date.now());
  const timer = setInterval(() => now.set(Date.now()), 30_000);
  inject(DestroyRef).onDestroy(() => clearInterval(timer));
  return now;
}

export function slaState(ticket: Ticket, kind: 'response' | 'resolution', now: number): SlaState {
  const due = kind === 'response' ? ticket.responseDueAt : ticket.resolutionDueAt;
  const completed = kind === 'response' ? ticket.firstResponseAt : ticket.resolvedAt;
  if (!due) return 'Not tracked';
  const deadline = Date.parse(due);
  if (!Number.isFinite(deadline)) return 'Not tracked';
  if (completed) return Date.parse(completed) <= deadline ? 'Met' : 'Completed late';
  if (kind === 'response' && ticket.status === 'Resolved') return 'No response';
  if (now > deadline) return 'Breached';
  const target = deadline - Date.parse(ticket.createdAt);
  return deadline - now <= target * 0.25 ? 'Due soon' : 'On track';
}
