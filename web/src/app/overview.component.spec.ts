import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { Overview } from './overview.component';
describe('Overview', () => {
  it('shows estimated activity and filters the roster to quiet and inactive members', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(Overview);
    fixture.componentInstance.section.set('Clan');
    fixture.detectChanges();
    TestBed.tick();
    await Promise.resolve();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/session').flush({ authenticated: false, name: null, loginAvailable: false });
    TestBed.tick();
    await Promise.resolve();
    const members = ['Active', 'Quiet', 'Inactive', 'Unavailable'].map((status, i) => ({
      name: 'Member ' + i, tag: '#M' + i, role: 'member', trophies: 1, donations: 2,
      activity: { status, signals: [], lastActiveAt: i ? null : new Date(Date.now() - 7200000).toISOString() },
    }));
    http.expectOne('/api/public/dashboard').flush({
      mode: 'Demo', intervalMinutes: 60, players: [], wars: [], attempts: [],
      clans: [{ tag: '#C', name: 'Clan', members, rosterAvailable: true, observedAt: new Date().toISOString() }],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('thead')?.textContent).toContain('Last active');
    const cells = el.querySelectorAll('tbody td[title]');
    expect(cells[0].getAttribute('title')).toContain('between observations');
    expect(cells[0].textContent).toContain('2h ago');
    expect(cells[3].textContent?.trim()).toBe('Unavailable');
    const filter = el.querySelector<HTMLSelectElement>('option[value="quiet"]')!.closest('select')!;
    const selectActivity = (value: string) => {
      filter.value = value;
      filter.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };
    selectActivity('quiet');
    expect(el.querySelectorAll('tbody tr')).toHaveLength(2);
    expect(el.querySelector('tbody')?.textContent).toContain('Quiet');
    expect(el.querySelector('tbody')?.textContent).toContain('Inactive');
    selectActivity('inactive');
    expect(el.querySelectorAll('tbody tr')).toHaveLength(1);
    expect(el.querySelector('tbody')?.textContent).toContain('Member 2');
    selectActivity('all');
    expect(el.querySelectorAll('tbody tr')).toHaveLength(4);
  });
  it('shows an actionable error without fixture fallback', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const f = TestBed.createComponent(Overview);
    f.detectChanges();
    TestBed.tick();
    await Promise.resolve();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/session').flush({ authenticated: false, name: null, loginAvailable: false });
    TestBed.tick();
    await Promise.resolve();
    http
      .expectOne('/api/public/dashboard')
      .flush({}, { status: 503, statusText: 'Unavailable' });
    await f.whenStable();
    f.detectChanges();
    expect(f.nativeElement.textContent).toContain('Unable to load your dashboard');
    expect(f.nativeElement.textContent).not.toContain('DEMO DATA');
  });

  it('sorts a roster copy without mutating the server response', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(Overview);
    const clan = {
      tag: '#P0Y28', name: 'Clan', level: 1, points: 1, observedAt: new Date().toISOString(),
      members: [
        { tag: '#P0Y29', name: 'Low', role: 'member', trophies: 1, donations: 1, rank: 2 },
        { tag: '#P0Y2L', name: 'High', role: 'leader', trophies: 2, donations: 2, rank: 1 },
      ],
      joined: [], left: [], rosterAvailable: true,
    };
    const original = clan.members.map((member) => member.tag);
    expect(fixture.componentInstance.members(clan)[0].name).toBe('High');
    expect(clan.members.map((member) => member.tag)).toEqual(original);
  });

  it('distinguishes remaining, missed and unavailable attacks', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(Overview);
    fixture.componentInstance.section.set('Wars');
    fixture.detectChanges();
    TestBed.tick();
    await Promise.resolve();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/session').flush({ authenticated: false, name: null, loginAvailable: false });
    TestBed.tick();
    await Promise.resolve();
    const report = {
      opponent: 'Guard', observedAt: '2026-12-30T10:00:00Z', attacksPerMember: 2, remaining: 1,
      members: [{ tag: '#ABC', name: 'Ember', used: 1, remaining: 1 }],
    };
    http.expectOne('/api/public/dashboard').flush({
      mode: 'Demo', intervalMinutes: 60, players: [], clans: [], attempts: [],
      wars: [{
        tag: '#XYZ', state: 'inWar', opponent: 'Wolves', observedAt: new Date().toISOString(),
        current: { ...report, status: 'Current' },
        recent: [
          { ...report, status: 'Final' },
          { ...report, observedAt: '2026-12-28T10:00:00Z', status: 'Final', members: null, remaining: null },
          { ...report, observedAt: '2026-12-26T10:00:00Z', status: 'Incomplete capture' },
        ],
      }],
    });
    await fixture.whenStable();
    fixture.detectChanges();
    const text = fixture.nativeElement.textContent;
    expect(text).toContain('Remaining attacks · 1');
    expect(text).toContain('Ember · 1 remaining');
    expect(text).toContain('Ember · 1 missed');
    expect(text).toContain('Missed attacks · Unavailable');
    expect(text).toContain('Incomplete capture');
    expect(text.match(/Ember · 1 missed/g)).toHaveLength(1);
  });
});
