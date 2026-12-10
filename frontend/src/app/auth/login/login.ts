import { Component, computed, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';

// Los errores de ASP.NET Identity llegan con un código; los traducimos
const IDENTITY_ERRORS: Record<string, string> = {
  DuplicateUserName: 'Ya existe una cuenta con ese email.',
  DuplicateEmail: 'Ya existe una cuenta con ese email.',
  InvalidEmail: 'El email no es válido.',
  InvalidUserName: 'El email no es válido.',
  PasswordTooShort: 'La contraseña debe tener al menos 8 caracteres.',
  PasswordRequiresDigit: 'La contraseña debe incluir al menos un número.',
  PasswordRequiresLower: 'La contraseña debe incluir al menos una letra minúscula.',
};

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder).nonNullable;

  // De la ruta: data: { mode: 'login' | 'register' }
  readonly mode = input<'login' | 'register'>('login');

  // De la URL: /login?returnUrl=/quizzes/123/edit
  readonly returnUrl = input<string>();

  protected readonly isRegister = computed(() => this.mode() === 'register');
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
  });

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.error.set(null);

    const { email, password } = this.form.getRawValue();

    try {
      if (this.isRegister()) {
        await this.auth.register(email.trim(), password);
      } else {
        await this.auth.login(email.trim(), password);
      }
      await this.router.navigateByUrl(this.safeReturnUrl());
    } catch (error) {
      this.error.set(this.errorMessage(error));
    } finally {
      this.submitting.set(false);
    }
  }

  // Solo volvemos a rutas de la propia app, nunca a otra web
  private safeReturnUrl(): string {
    const url = this.returnUrl();
    return url && url.startsWith('/') && !url.startsWith('//') ? url : '/quizzes';
  }

  private errorMessage(error: unknown): string {
    if (!(error instanceof HttpErrorResponse)) {
      return 'Ha ocurrido un error. Inténtalo de nuevo.';
    }

    if (error.status === 401) {
      return 'Email o contraseña incorrectos.';
    }

    if (error.status === 400 && error.error?.errors) {
      const codes = Object.keys(error.error.errors as Record<string, string[]>);
      const messages = codes.map(code => IDENTITY_ERRORS[code] ?? 'Revisa los datos e inténtalo de nuevo.');
      return [...new Set(messages)].join(' ');
    }

    return 'No se ha podido conectar con el servidor. Inténtalo de nuevo.';
  }
}