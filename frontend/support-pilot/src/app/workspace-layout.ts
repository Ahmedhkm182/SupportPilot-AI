import { Component, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Api } from './core/api';
import { Icon } from './core/icon';
import { WorkspaceUi } from './core/workspace-ui';
import { TicketDialog } from './features/ticket-dialog';

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Icon, TicketDialog],
  templateUrl: './workspace-layout.html',
})
export class WorkspaceLayout {
  readonly api = inject(Api);
  readonly ui = inject(WorkspaceUi);
  readonly menuOpen = signal(false);
  readonly navigation = [
    { label: 'Dashboard', path: '/dashboard', icon: 'dashboard' },
    { label: 'Tickets', path: '/tickets', icon: 'tickets' },
    { label: 'AI Assistant', path: '/assistant', icon: 'spark' },
    { label: 'Knowledge Base', path: '/knowledge', icon: 'book' },
  ];
  ngOnInit() { this.api.enterWorkspace(); }
  ngOnDestroy() { this.api.leaveWorkspace(); }
}
