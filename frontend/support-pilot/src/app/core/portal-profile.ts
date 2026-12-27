import { Injectable, signal } from '@angular/core';

export interface PortalIdentity { reference: string; name: string; }

@Injectable({ providedIn: 'root' })
export class PortalProfile {
  private readonly key = 'supportpilot-demo-customer';
  readonly identity = signal<PortalIdentity>(this.read());
  private read(): PortalIdentity {
    try {
      const value = JSON.parse(localStorage.getItem(this.key) ?? 'null') as PortalIdentity | null;
      if (value?.reference && value?.name) return value;
    } catch { /* Use the demo profile when storage is unavailable. */ }
    return { reference: 'C-DEMO', name: 'Demo customer' };
  }
  save(reference: string, name: string) {
    const value = { reference: reference.trim(), name: name.trim() };
    this.identity.set(value);
    try { localStorage.setItem(this.key, JSON.stringify(value)); } catch { /* Session only. */ }
  }
}
