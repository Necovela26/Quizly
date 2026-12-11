import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { HEALTH_MAX_RETRIES, HEALTH_RETRY_DELAY_MS } from './core/health.service';

describe('App', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();

    http = TestBed.inject(HttpTestingController);

    // Reloj falso: podemos adelantar los 5 segundos entre intentos sin esperarlos
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  // Responde a la petición de /api/health pendiente
  function answerHealth(ok: boolean): void {
    const request = http.expectOne(req => req.url.endsWith('/api/health'));

    if (ok) {
      request.flush({ status: 'ok', database: 'connected' });
    } else {
      request.flush(null, { status: 503, statusText: 'Service Unavailable' });
    }
  }

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('should not show any banner when the API responds', () => {
    const fixture = TestBed.createComponent(App);
    answerHealth(true);
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent;
    expect(text).not.toContain('Despertando');
    expect(text).not.toContain('No hay conexión');
  });

  it('should show the waking banner until the API wakes up', () => {
    const fixture = TestBed.createComponent(App);

    // Primer intento: falla
    answerHealth(false);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Despertando');
    expect(fixture.nativeElement.textContent).not.toContain('No hay conexión');

    // 5 segundos después, segundo intento: responde
    vi.advanceTimersByTime(HEALTH_RETRY_DELAY_MS);
    answerHealth(true);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).not.toContain('Despertando');
  });

  it('should show the warning when the API never answers', () => {
    const fixture = TestBed.createComponent(App);

    answerHealth(false);
    for (let i = 0; i < HEALTH_MAX_RETRIES; i++) {
      vi.advanceTimersByTime(HEALTH_RETRY_DELAY_MS);
      answerHealth(false);
    }
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('No hay conexión');
    expect(fixture.nativeElement.textContent).not.toContain('Despertando');
  });
});