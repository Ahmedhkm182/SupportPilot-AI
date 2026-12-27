import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Api, Ticket } from '../core/api';
import { Dashboard } from './dashboard';

describe('Dashboard', () => {
  it('calculates ticket metrics from the API data', async () => {
    const tickets: Ticket[] = [
      { id: 1, subject: 'Example', description: 'Example issue', status: 'Open', priority: 'Normal', createdAt: '2026-01-01T00:00:00Z', messages: [] },
      { id: 2, subject: 'Another', description: 'Example issue', status: 'Resolved', priority: 'Normal', createdAt: '2026-01-02T00:00:00Z', messages: [] },
    ];
    await TestBed.configureTestingModule({
      imports: [Dashboard],
      providers: [
        provideRouter([]),
        { provide: Api, useValue: { tickets: signal(tickets), loading: signal(false), error: signal('') } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(Dashboard);
    fixture.detectChanges();
    expect(fixture.componentInstance.metrics().map(m => m.value)).toEqual([2, 1, 0, 1]);
    expect(fixture.nativeElement.textContent).toContain('Example');
  });
});
