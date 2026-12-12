import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PageHeader } from './page-header';

@Component({
  imports: [PageHeader],
  template: `
    <app-page-header title="Users">
      <button type="button">Add staff user</button>
    </app-page-header>
  `,
})
class Host {}

describe('PageHeader', () => {
  it('shows the page name as the heading and the actions at the end of the row', () => {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('h1')?.textContent?.trim()).toBe('Users');
    expect(element.querySelector('.actions button')?.textContent?.trim()).toBe('Add staff user');
  });
});
