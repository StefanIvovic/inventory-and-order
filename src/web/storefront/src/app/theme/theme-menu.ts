import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatTooltipModule } from '@angular/material/tooltip';
import { palettes, themeModes } from './palettes';
import { ThemeService } from './theme.service';

@Component({
  selector: 'app-theme-menu',
  imports: [MatButtonModule, MatIconModule, MatMenuModule, MatTooltipModule],
  template: `
    <button matIconButton type="button" aria-label="Theme" matTooltip="Theme" [matMenuTriggerFor]="menu">
      <mat-icon>palette</mat-icon>
    </button>
    <mat-menu #menu="matMenu">
      <div role="group" aria-label="Mode">
        @for (option of modes; track option.code) {
          <button
            mat-menu-item
            type="button"
            role="menuitemradio"
            [attr.aria-checked]="theme.mode() === option.code"
            (click)="theme.setMode(option.code)"
          >
            <mat-icon>{{ option.icon }}</mat-icon>
            <span class="label">{{ option.name }}</span>
            @if (theme.mode() === option.code) {
              <span class="current material-symbols-outlined" aria-hidden="true">check</span>
            }
          </button>
        }
      </div>
      <div role="separator" class="divider"></div>
      <div role="group" aria-label="Color">
        @for (palette of palettes; track palette.code) {
          <button
            mat-menu-item
            type="button"
            role="menuitemradio"
            [attr.aria-checked]="theme.palette() === palette.code"
            (click)="theme.setPalette(palette.code)"
          >
            <span class="swatch" aria-hidden="true" [attr.data-palette]="palette.code"></span>
            <span class="label">{{ palette.name }}</span>
            @if (theme.palette() === palette.code) {
              <span class="current material-symbols-outlined" aria-hidden="true">check</span>
            }
          </button>
        }
      </div>
    </mat-menu>
  `,
  styles: `
    .swatch {
      display: inline-block;
      width: 20px;
      height: 20px;
      border-radius: 50%;
      margin-inline-end: var(--space-4);
      vertical-align: middle;
      background: var(--mat-sys-primary);
      border: 1px solid var(--mat-sys-outline-variant);
    }
    .current {
      margin-inline-start: var(--space-4);
      font-size: 20px;
      vertical-align: middle;
      color: var(--mat-sys-primary);
    }
    .divider {
      border-top: 1px solid var(--mat-sys-outline-variant);
      margin: var(--space-2) 0;
    }
  `,
})
export class ThemeMenu {
  protected readonly theme = inject(ThemeService);
  protected readonly modes = themeModes;
  protected readonly palettes = palettes;
}
