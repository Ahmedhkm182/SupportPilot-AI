import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { statusLabel, Ticket } from '../core/api';
import { Icon } from '../core/icon';

@Component({
  selector: 'sp-ticket-table',
  imports: [DatePipe, RouterLink, Icon],
  template: `
    @if (tickets().length) {
      <div class="table-scroll"><table>
        <thead><tr><th>Ticket</th><th>Status</th><th>Created</th><th><span class="sr-only">Details</span></th></tr></thead>
        <tbody>
          @for (ticket of tickets(); track ticket.id) {
            <tr>
              <td><a class="ticket-link" [routerLink]="['/tickets', ticket.id]"><span class="ticket-id">#{{ ticket.id }}</span><strong>{{ ticket.subject }}</strong></a></td>
              <td><span class="badge" [class.open]="ticket.status === 'Open'" [class.progress]="ticket.status === 'InProgress'" [class.resolved]="ticket.status === 'Resolved'"><i></i>{{ label(ticket.status) }}</span></td>
              <td class="date-cell">{{ ticket.createdAt | date:'MMM d, y' }}</td>
              <td><a class="row-arrow" [routerLink]="['/tickets', ticket.id]" [attr.aria-label]="'View ticket ' + ticket.id"><sp-icon name="arrow" /></a></td>
            </tr>
          }
        </tbody>
      </table></div>
    } @else {
      <div class="empty-state"><span class="empty-icon"><sp-icon name="inbox" /></span><strong>No tickets to show</strong><p>Tickets will appear here when they are created.</p></div>
    }
  `,
})
export class TicketTable {
  tickets = input.required<Ticket[]>();
  label = statusLabel;
}
