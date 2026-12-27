import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Api } from './core/api';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  templateUrl: './app.html',
})
export class App {
  readonly api = inject(Api);
  ngOnInit() { void this.api.initialize(); }
}
