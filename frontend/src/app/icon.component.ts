import { Component, input } from '@angular/core';
@Component({
  selector: 'app-icon',
  standalone: true,
  template: `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path [attr.d]="paths[name()] || paths['software']" /></svg>`,
  styles: [`:host{display:inline-flex;width:32px;height:32px;flex-shrink:0}svg{width:100%;height:100%}`]
})
export class IconComponent {
  name = input('software');
  readonly paths: Record<string, string> = {
    software: 'M3 3h18v18H3z M3 7h18 M7 12l-3 3 3 3 M17 12l3 3-3 3 M13 11l-2 8',
    modernization: 'M9 3h6l1 3 3 1 2 5-2 5-3 1-1 3H9l-1-3-3-1-2-5 2-5 3-1z M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8',
    quality: 'M12 2l9 4v6c0 5-5 9-9 10-4-1-9-5-9-10V6z M8 12l3 3 5-6',
    team: 'M9 10a3 3 0 1 0 0-6 3 3 0 0 0 0 6 M16 11a3 3 0 1 0 0-6 M2 21v-3c0-4 14-4 14 0v3 M17 15c4 0 5 2 5 4v2',
    banking: 'M2 8l10-6 10 6H2z M4 10v9 M9 10v9 M15 10v9 M20 10v9 M2 22h20 M3 19h18',
    telecom: 'M12 4l-7 18 M12 4l7 18 M8 15h8 M10 10h4 M3 4a11 11 0 0 0 0 8 M21 4a11 11 0 0 1 0 8 M6 5a6 6 0 0 0 0 6 M18 5a6 6 0 0 1 0 6',
    government: 'M3 22V7h18v15 M7 7V3h10v4 M7 11h2 M15 11h2 M7 15h2 M15 15h2 M10 22v-4h4v4',
    pin: 'M20 10c0 6-8 12-8 12S4 16 4 10a8 8 0 0 1 16 0 M12 7a3 3 0 1 0 0 6 3 3 0 0 0 0-6',
    mail: 'M3 5h18v14H3z M3 5l9 8 9-8',
    arrow: 'M4 12h16 M14 6l6 6-6 6'
  };
}
