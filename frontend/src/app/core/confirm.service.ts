import { Injectable, signal } from '@angular/core';

export interface ConfirmOptions {
  title: string;
  message: string;
  confirmText?: string;
  cancelText?: string;
  danger?: boolean; // acción destructiva: botón rojo
}

interface PendingConfirm extends Required<ConfirmOptions> {
  resolve: (confirmed: boolean) => void;
}

@Injectable({ providedIn: 'root' })
export class ConfirmService {
  // La confirmación que se está mostrando (null si no hay ninguna)
  readonly pending = signal<PendingConfirm | null>(null);

  confirm(options: ConfirmOptions): Promise<boolean> {
    // Si ya había una abierta, la damos por cancelada
    this.pending()?.resolve(false);

    return new Promise<boolean>(resolve => {
      this.pending.set({
        confirmText: 'Aceptar',
        cancelText: 'Cancelar',
        danger: false,
        ...options,
        resolve,
      });
    });
  }

  close(confirmed: boolean): void {
    const pending = this.pending();
    if (!pending) {
      return;
    }

    this.pending.set(null);
    pending.resolve(confirmed);
  }
}