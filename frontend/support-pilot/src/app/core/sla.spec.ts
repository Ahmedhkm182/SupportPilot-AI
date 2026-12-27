import { Ticket } from './api';
import { slaState } from './sla';

const ticket: Ticket = {
  id: 1, subject: 'Example', description: 'Example', status: 'Open', priority: 'Normal',
  createdAt: '2026-01-01T00:00:00Z', messages: [],
  responseDueAt: '2026-01-01T04:00:00Z', resolutionDueAt: '2026-01-02T00:00:00Z',
};

describe('SLA state', () => {
  it('tracks deadlines and completed responses', () => {
    expect(slaState(ticket, 'response', Date.parse('2026-01-01T02:00:00Z'))).toBe('On track');
    expect(slaState(ticket, 'response', Date.parse('2026-01-01T03:30:00Z'))).toBe('Due soon');
    expect(slaState(ticket, 'response', Date.parse('2026-01-01T05:00:00Z'))).toBe('Breached');
    expect(slaState({ ...ticket, firstResponseAt: '2026-01-01T03:00:00Z' }, 'response', Date.now())).toBe('Met');
  });
  it('handles legacy and resolved tickets', () => {
    expect(slaState({ ...ticket, responseDueAt: null }, 'response', Date.now())).toBe('Not tracked');
    expect(slaState({ ...ticket, status: 'Resolved' }, 'response', Date.now())).toBe('No response');
  });
});
