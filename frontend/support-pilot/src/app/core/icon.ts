import { Component, input } from '@angular/core';

const paths: Record<string, string> = {
  brand: 'M12 3 3 8v8l9 5 9-5V8l-9-5Z M3 8l9 5 9-5 M12 13v8',
  dashboard: 'M3 3h8v8H3z M15 3h6v8h-6z M3 15h8v6H3z M15 15h6v6h-6z',
  tickets: 'M3 7a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v3a2 2 0 0 0 0 4v3a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-3a2 2 0 0 0 0-4z M13 6v3m0 3v2m0 3v1',
  spark: 'M12 2l2.4 7.6L22 12l-7.6 2.4L12 22l-2.4-7.6L2 12l7.6-2.4z M20 2v4m-2-2h4',
  book: 'M3 5c4-1 7 0 9 2 2-2 5-3 9-2v14c-4-1-7 0-9 2-2-2-5-3-9-2z M12 7v14',
  plus: 'M12 5v14 M5 12h14',
  search: 'M10.5 17a6.5 6.5 0 1 0 0-13 6.5 6.5 0 0 0 0 13z M15 15l6 6',
  clock: 'M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20z M12 6v6l4 3',
  check: 'M22 12a10 10 0 1 1-4-8 M8 12l3 3 10-10',
  inbox: 'M4 4h16l2 11v5H2v-5z M2 15h6l2 3h4l2-3h6',
  activity: 'M2 12h5l3-8 4 16 3-8h5',
  arrow: 'M4 12h16 M14 6l6 6-6 6',
  chevron: 'M7 10l5 5 5-5',
  close: 'M6 6l12 12 M18 6 6 18',
  menu: 'M3 6h18 M3 12h18 M3 18h18',
  send: 'M22 2 9 15 M22 2l-8 20-5-7-7-5z',
  back: 'M20 12H4 M10 6l-6 6 6 6',
  file: 'M5 2h9l5 5v15H5z M14 2v6h5 M8 12h8 M8 16h8',
  panel: 'M3 4h18v16H3z M9 4v16',
};

@Component({
  selector: 'sp-icon',
  template: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path [attr.d]="path()" /></svg>',
  styles: [':host{display:inline-flex;width:1.25rem;height:1.25rem;flex-shrink:0}svg{width:100%;height:100%}'],
})
export class Icon {
  name = input.required<string>();
  path() { return paths[this.name()] ?? paths['file']; }
}
