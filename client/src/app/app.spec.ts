import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { App } from './app';

describe('App', () => {
  it('links the two screens', async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([])],
    }).compileComponents();

    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const links = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLAnchorElement>('nav a'));

    expect(links.map((link) => link.textContent?.trim())).toEqual(['Search', 'History']);
    expect(links.map((link) => link.getAttribute('href'))).toEqual(['/search', '/history']);
  });
});
