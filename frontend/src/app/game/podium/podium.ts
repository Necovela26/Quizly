import { Component, computed, input } from '@angular/core';
import { RankingEntry } from '../game.models';

interface PodiumStep {
  entry: RankingEntry;
  place: number;
}

@Component({
  selector: 'app-podium',
  templateUrl: './podium.html',
  styleUrl: './podium.scss',
})
export class Podium {
  readonly ranking = input.required<RankingEntry[]>();

  // Apodo a resaltar (en el móvil, el del propio jugador)
  readonly highlight = input<string>();

  // Orden visual del podio: 2º a la izquierda, 1º en el centro, 3º a la derecha
  protected readonly steps = computed(() => {
    const [first, second, third] = this.ranking();

    return [
      { entry: second, place: 2 },
      { entry: first, place: 1 },
      { entry: third, place: 3 },
    ].filter((step): step is PodiumStep => step.entry !== undefined);
  });

  // Del 4º en adelante
  protected readonly others = computed(() => this.ranking().slice(3));

  protected medal(place: number): string {
    return ['🥇', '🥈', '🥉'][place - 1];
  }
}