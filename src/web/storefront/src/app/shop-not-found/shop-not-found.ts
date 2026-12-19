import { Component } from '@angular/core';
import { MatCardModule } from '@angular/material/card';

@Component({
  selector: 'app-shop-not-found',
  imports: [MatCardModule],
  template: `
    <main class="center">
      <mat-card appearance="outlined">
        <mat-card-content>
          <h1>This shop doesn't exist.</h1>
        </mat-card-content>
      </mat-card>
    </main>
  `,
  styles: `
    .center {
      display: grid;
      place-items: center;
      min-height: 100vh;
    }

    mat-card {
      width: min(24rem, 90vw);
    }

    h1 {
      margin: 0;
      font: var(--mat-sys-title-large);
    }
  `,
})
export class ShopNotFound {}
