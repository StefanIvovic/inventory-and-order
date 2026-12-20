import { Component, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { SessionService } from './session.service';

@Component({
  selector: 'app-sign-in-prompt',
  imports: [MatCardModule, MatButtonModule, MatIconModule],
  template: `
    <mat-card appearance="outlined">
      <div class="state">
        <p>{{ message() }}</p>
        <button matButton="filled" type="button" (click)="session.signIn()"><mat-icon>login</mat-icon>Sign in</button>
      </div>
    </mat-card>
  `,
})
export class SignInPrompt {
  protected readonly session = inject(SessionService);
  readonly message = input.required<string>();
}
