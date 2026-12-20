import { Component, computed, inject } from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { PageHeader } from '../layout/page-header';
import { SessionService } from '../session/session.service';
import { SignInPrompt } from '../session/sign-in-prompt';

@Component({
  selector: 'app-account',
  imports: [MatCardModule, PageHeader, SignInPrompt],
  template: `
    <app-page-header title="Your account" />
    @if (user(); as current) {
      <mat-card appearance="outlined">
        <div class="details">
          <p data-field="email">Email: {{ current.email ?? current.userId }}</p>
          <p data-field="shop">Shop: {{ session.shopName() }}</p>
        </div>
      </mat-card>
    } @else {
      <app-sign-in-prompt message="Sign in to see your account." />
    }
  `,
  styles: `
    .details {
      display: flex;
      flex-direction: column;
      gap: var(--space-3);
      padding: var(--space-5);
    }

    .details p {
      margin: 0;
    }
  `,
})
export class Account {
  protected readonly session = inject(SessionService);

  protected readonly user = computed(() => {
    const state = this.session.state();
    return state.kind === 'signed-in' ? state.user : null;
  });
}
