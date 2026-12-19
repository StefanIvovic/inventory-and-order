import { Component, input } from '@angular/core';
import { version } from '../../../package.json';

@Component({
  selector: 'app-footer',
  template: `
    <footer>
      <span>{{ shop() }}</span>
      <span>Version {{ version }}</span>
      <span>© {{ year }} Inventory and Order</span>
    </footer>
  `,
  styles: `
    footer {
      display: flex;
      flex-wrap: wrap;
      justify-content: center;
      gap: var(--space-5);
      padding: var(--space-4) var(--space-5);
      border-top: 1px solid var(--mat-sys-outline-variant);
      font: var(--mat-sys-body-small);
      color: var(--mat-sys-on-surface-variant);
    }
  `,
})
export class AppFooter {
  readonly shop = input.required<string>();
  protected readonly version = version;
  protected readonly year = new Date().getFullYear();
}
