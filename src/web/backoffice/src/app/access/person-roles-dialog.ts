import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSlideToggleChange, MatSlideToggleModule } from '@angular/material/slide-toggle';
import { problemOf } from '../problems';
import { Role } from '../roles/roles-api';
import { SessionService } from '../session/session.service';
import { AccessApi } from './access-api';
import { AccessSection } from './access-services';

export interface PersonRolesDialogData {
  person: { id: string; email: string | null };
  sections: AccessSection[];
}

const notKnown = "This service doesn't know this person yet. Someone added moments ago can take a few seconds to appear.";
const noLongerAllowed = 'You can no longer assign roles here.';

type SectionState = { kind: 'loading' } | { kind: 'failed'; message: string; retry: boolean } | { kind: 'loaded'; held: Set<string>; canAssign: boolean };

interface SectionView {
  section: AccessSection;
  state: SectionState;
  saving: Set<string>;
  error: string | null;
}

@Component({
  selector: 'app-person-roles-dialog',
  imports: [MatDialogModule, MatButtonModule, MatSlideToggleModule, MatProgressBarModule],
  template: `
    <h2 mat-dialog-title>Roles for {{ data.person.email ?? 'this person' }}</h2>
    <mat-dialog-content>
      @if (session.retryNeeded()) {
        <div class="notice" role="status">
          <span>Sign-in service is unavailable.</span>
          <button mat-button type="button" (click)="session.retry()">Try again</button>
        </div>
      }
      @for (view of views(); track view.section.service.url) {
        <section [attr.data-service]="view.section.service.label">
          <h3>{{ view.section.service.label }}</h3>
          @switch (view.state.kind) {
            @case ('loading') {
              <mat-progress-bar mode="indeterminate" [attr.aria-label]="'Loading ' + view.section.service.label" />
            }
            @case ('failed') {
              <p class="error" role="alert">{{ failure(view) }}</p>
              @if (canRetry(view)) {
                <button mat-button type="button" (click)="load(view.section)">Try again</button>
              }
            }
            @case ('loaded') {
              @if (view.error; as message) {
                <p class="error" role="alert">{{ message }}</p>
                @if (view.error === notKnown) {
                  <button mat-button type="button" (click)="load(view.section)">Try again</button>
                }
              }
              @for (role of view.section.roles; track role.name) {
                <div class="role">
                  <mat-slide-toggle
                    [attr.data-role]="role.name"
                    [checked]="isHeld(view, role)"
                    [disabled]="!canChange(view, role)"
                    (change)="toggle(view.section, role, $event)"
                    >{{ role.displayName }}</mat-slide-toggle
                  >
                  <span class="allows">{{ allows(role) }}</span>
                </div>
              }
            }
          }
        </section>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" (click)="close()">Close</button>
    </mat-dialog-actions>
  `,
  styles: `
    mat-dialog-content {
      display: flex;
      flex-direction: column;
      gap: 1rem;
      min-width: min(28rem, 80vw);
    }
    section {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
    }
    h3 {
      font: var(--mat-sys-title-small);
      margin: 0;
    }
    .role {
      display: flex;
      flex-direction: column;
    }
    .allows {
      font: var(--mat-sys-body-small);
      color: var(--mat-sys-on-surface-variant);
      padding-inline-start: 3.5rem;
    }
    .error {
      color: var(--mat-sys-error);
    }
    .notice {
      display: flex;
      align-items: center;
      justify-content: space-between;
      background: var(--mat-sys-error-container);
      color: var(--mat-sys-on-error-container);
      padding: 0.25rem 0.75rem;
    }
  `,
})
export class PersonRolesDialog {
  protected readonly session = inject(SessionService);
  protected readonly data = inject<PersonRolesDialogData>(MAT_DIALOG_DATA);
  private readonly api = inject(AccessApi);
  private readonly dialog = inject<MatDialogRef<PersonRolesDialog, boolean>>(MatDialogRef);

  protected readonly notKnown = notKnown;
  protected readonly views = signal<SectionView[]>(
    this.data.sections.map((section) => ({ section, state: { kind: 'loading' }, saving: new Set<string>(), error: null })),
  );
  private changed = false;

  constructor() {
    for (const section of this.data.sections) {
      this.load(section);
    }
  }

  protected load(section: AccessSection): void {
    this.update(section, () => ({ state: { kind: 'loading' }, error: null }));
    this.api.userRoles(section.service, this.data.person.id).subscribe({
      next: (roles) => this.update(section, () => ({ state: { kind: 'loaded', held: new Set(roles.roles), canAssign: roles.actions.canAssignRoles } })),
      error: (error: unknown) => {
        const status = problemOf(error)?.status;
        const state: SectionState =
          status === 404
            ? { kind: 'failed', message: notKnown, retry: true }
            : status === 403
              ? { kind: 'failed', message: noLongerAllowed, retry: false }
              : { kind: 'failed', message: `${section.service.label} is unavailable.`, retry: true };
        this.update(section, () => ({ state }));
      },
    });
  }

  protected failure(view: SectionView): string {
    return view.state.kind === 'failed' ? view.state.message : '';
  }

  protected canRetry(view: SectionView): boolean {
    return view.state.kind === 'failed' && view.state.retry;
  }

  protected isHeld(view: SectionView, role: Role): boolean {
    return view.state.kind === 'loaded' && view.state.held.has(role.name);
  }

  protected canChange(view: SectionView, role: Role): boolean {
    if (view.state.kind !== 'loaded' || view.saving.has(role.name)) {
      return false;
    }

    return view.state.canAssign || view.state.held.has(role.name);
  }

  protected allows(role: Role): string {
    return role.permissions.map((permission) => permission.displayName).join(', ');
  }

  protected toggle(section: AccessSection, role: Role, event: MatSlideToggleChange): void {
    const on = event.checked;
    this.update(section, (view) => ({ error: null, saving: new Set(view.saving).add(role.name) }));
    const request = on ? this.api.assign(section.service, this.data.person.id, role.name) : this.api.remove(section.service, this.data.person.id, role.name);
    request.subscribe({
      next: () => {
        this.changed = true;
        this.update(section, (view) => {
          if (view.state.kind !== 'loaded') {
            return {};
          }

          const held = new Set(view.state.held);
          if (on) {
            held.add(role.name);
          } else {
            held.delete(role.name);
          }

          return { state: { ...view.state, held }, saving: without(view.saving, role.name) };
        });
      },
      error: (error: unknown) => {
        event.source.checked = !on;
        this.update(section, (view) => ({ error: refusal(error), saving: without(view.saving, role.name) }));
      },
    });
  }

  protected close(): void {
    this.dialog.close(this.changed);
  }

  private update(section: AccessSection, change: (view: SectionView) => Partial<SectionView>): void {
    this.views.update((views) => views.map((view) => (view.section === section ? { ...view, ...change(view) } : view)));
  }
}

function refusal(error: unknown): string {
  const problem = problemOf(error);
  if ((problem?.status === 409 || problem?.status === 422) && problem.detail) {
    return problem.detail;
  }

  if (problem?.status === 403) {
    return noLongerAllowed;
  }

  if (problem?.status === 404) {
    return notKnown;
  }

  return 'The role could not be changed.';
}

function without(names: Set<string>, name: string): Set<string> {
  const next = new Set(names);
  next.delete(name);
  return next;
}
