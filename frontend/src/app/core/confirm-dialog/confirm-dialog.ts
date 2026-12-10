import { Component, ElementRef, effect, inject, viewChild } from '@angular/core';
import { ConfirmService } from '../confirm.service';

@Component({
  selector: 'app-confirm-dialog',
  templateUrl: './confirm-dialog.html',
  styleUrl: './confirm-dialog.scss',
})
export class ConfirmDialog {
  protected readonly confirmService = inject(ConfirmService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    // Abre o cierra el <dialog> según haya o no una confirmación pendiente
    effect(() => {
      const dialog = this.dialog().nativeElement;
      const isPending = this.confirmService.pending() !== null;

      if (isPending && !dialog.open) {
        dialog.showModal();
      } else if (!isPending && dialog.open) {
        dialog.close();
      }
    });
  }

  // Tecla Esc
  protected onCancel(event: Event): void {
    event.preventDefault();
    this.confirmService.close(false);
  }

  // Clic fuera del recuadro (en el fondo oscuro)
  protected onBackdropClick(event: MouseEvent): void {
    if (event.target === this.dialog().nativeElement) {
      this.confirmService.close(false);
    }
  }
}