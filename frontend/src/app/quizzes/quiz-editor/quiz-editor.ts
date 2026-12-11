import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormArray, FormBuilder, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { QuizService } from '../quiz.service';
import { Difficulty, GenerateQuizRequest, Quiz, QuizRequest } from '../quiz.models';
import { ConfirmService } from '../../core/confirm.service';

const OPTIONS_PER_QUESTION = 4;
const DEFAULT_TIME_LIMIT = 20;
const MAX_QUESTIONS = 50;



type QuestionForm = FormGroup<{
  text: FormControl<string>;
  timeLimitSeconds: FormControl<number>;
  correctIndex: FormControl<number>;
  options: FormArray<FormControl<string>>;
}>;

@Component({
  selector: 'app-quiz-editor',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './quiz-editor.html',
  styleUrl: './quiz-editor.scss',
})
export class QuizEditor implements OnInit {
  private readonly fb = inject(FormBuilder).nonNullable;
  private readonly quizService = inject(QuizService);
  private readonly router = inject(Router);
  private readonly confirmService = inject(ConfirmService);
  protected readonly isPublic = signal(false);
  

  // Llega solo desde la URL /quizzes/:id/edit (gracias a withComponentInputBinding)
  readonly id = input<string>();

  // Llega de /quizzes/new?ai=1 (botón "Crear con IA")
  readonly ai = input<string>();

  protected readonly isEdit = computed(() => this.id() !== undefined);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly serverErrors = signal<string[]>([]);

  protected readonly optionLetters = ['A', 'B', 'C', 'D'];
  protected readonly maxQuestions = MAX_QUESTIONS;

  // ===== Generación con IA =====
  protected readonly aiPanelOpen = signal(false);
  protected readonly generating = signal(false);
  protected readonly aiError = signal<string | null>(null);
  protected readonly aiDraftLoaded = signal(false);

  protected readonly aiForm = this.fb.group({
    topic: ['', [Validators.required, Validators.maxLength(200)]],
    instructions: ['', Validators.maxLength(500)],
    questionCount: [5, [Validators.required, Validators.min(3), Validators.max(15)]],
    difficulty: ['medium' as Difficulty],
  });

  protected readonly form = this.fb.group({
    title: ['', [Validators.required, Validators.maxLength(100)]],
    description: ['', Validators.maxLength(500)],
    questions: new FormArray<QuestionForm>([]),
  });

  protected get questions() {
    return this.form.controls.questions;
  }

  ngOnInit(): void {

    if (this.ai()) {
      this.aiPanelOpen.set(true);
    }
    const id = this.id();

    if (id) {
      this.loadQuiz(id);
    } else {
      this.addQuestion(); // un quiz nuevo empieza con una pregunta vacía
    }
  }

  // ===== Preguntas =====

  protected addQuestion(): void {
    this.questions.push(this.createQuestion());
  }

  protected removeQuestion(index: number): void {
    this.questions.removeAt(index);
  }

  protected moveQuestion(index: number, direction: -1 | 1): void {
    const target = index + direction;
    if (target < 0 || target >= this.questions.length) {
      return;
    }

    const question = this.questions.at(index);
    this.questions.removeAt(index);
    this.questions.insert(target, question);
  }

  protected markCorrect(question: QuestionForm, optionIndex: number): void {
    question.controls.correctIndex.setValue(optionIndex);
  }

  protected optionsInvalid(question: QuestionForm): boolean {
    return question.controls.options.controls.some(option => option.touched && option.invalid);
  }

  // ===== Guardar =====

  protected save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched(); // muestra todos los errores de golpe
      return;
    }

    this.saving.set(true);
    this.serverErrors.set([]);

    const request = this.toRequest();
    const id = this.id();
    const save$ = id
      ? this.quizService.update(id, request)
      : this.quizService.create(request);

    save$.subscribe({
      next: () => this.router.navigate(['/quizzes']),
      error: (error: HttpErrorResponse) => {
        this.saving.set(false);
        this.serverErrors.set(this.extractErrors(error));
      },
    });
  }

    // ===== Generar con IA =====

  protected async generateWithAi(): Promise<void> {
    if (this.aiForm.invalid) {
      this.aiForm.markAllAsTouched();
      return;
    }

    if (this.hasContent()) {
      const confirmed = await this.confirmService.confirm({
        title: '¿Sustituir las preguntas?',
        message: 'Las preguntas que has escrito se sustituirán por las que genere la IA.',
        confirmText: 'Sustituir',
      });

      if (!confirmed) {
        return;
      }
    }

    const value = this.aiForm.getRawValue();
    const request: GenerateQuizRequest = {
      topic: value.topic.trim(),
      instructions: value.instructions.trim() || null,
      questionCount: value.questionCount,
      difficulty: value.difficulty,
    };

    this.generating.set(true);
    this.aiError.set(null);

    this.quizService.generate(request).subscribe({
      next: draft => {
        this.fillForm(draft);
        this.generating.set(false);
        this.aiPanelOpen.set(false);
        this.aiDraftLoaded.set(true);
      },
      error: (error: HttpErrorResponse) => {
        this.generating.set(false);
        this.aiError.set(this.aiErrorMessage(error));
      },
    });
  }

  // ¿Hay algo escrito en las preguntas?
  private hasContent(): boolean {
    return this.questions.controls.some(question =>
      question.controls.text.value.trim() !== '' ||
      question.controls.options.controls.some(option => option.value.trim() !== ''));
  }

  private aiErrorMessage(error: HttpErrorResponse): string {
    if (error.status === 429) {
      return error.error?.detail
        ?? 'Has generado varios quizzes seguidos. Espera un minuto y vuelve a intentarlo.';
    }

    if (error.status === 400 && error.error?.errors) {
      return Object.values(error.error.errors as Record<string, string[]>).flat().join(' ');
    }

    return error.error?.detail ?? 'No se ha podido generar el quiz. Inténtalo de nuevo.';
  }

  // ===== Conversiones =====

  private createQuestion(
    text = '',
    timeLimitSeconds = DEFAULT_TIME_LIMIT,
    options: string[] = Array(OPTIONS_PER_QUESTION).fill(''),
    correctIndex = 0,
  ): QuestionForm {
    return this.fb.group({
      text: [text, [Validators.required, Validators.maxLength(300)]],
      timeLimitSeconds: [timeLimitSeconds, [Validators.required, Validators.min(5), Validators.max(120)]],
      correctIndex: [correctIndex],
      options: this.fb.array(
        options.map(option => this.fb.control(option, [Validators.required, Validators.maxLength(150)])),
      ),
    });
  }

  private loadQuiz(id: string): void {
    this.loading.set(true);

    this.quizService.getById(id).subscribe({
      next: quiz => {
        this.fillForm(quiz);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.serverErrors.set(['No se ha encontrado el quiz.']);
      },
    });
  }

    private fillForm(quiz: QuizRequest): void {
      this.isPublic.set(quiz.isPublic ?? false);
      this.form.patchValue({
        title: quiz.title,
        description: quiz.description ?? '',
      });

    this.questions.clear();
    for (const question of quiz.questions) {
      this.questions.push(this.createQuestion(
        question.text,
        question.timeLimitSeconds,
        question.options.map(o => o.text),
        question.options.findIndex(o => o.isCorrect),
      ));
    }
  }

  private toRequest(): QuizRequest {
    const value = this.form.getRawValue();

    return {
      title: value.title.trim(),
      description: value.description.trim() || null,
      isPublic: this.isPublic(),
      questions: value.questions.map(question => ({
        text: question.text.trim(),
        timeLimitSeconds: question.timeLimitSeconds,
        options: question.options.map((text, index) => ({
          text: text.trim(),
          isCorrect: index === question.correctIndex,
        })),
      })),
    };
  }

  private extractErrors(error: HttpErrorResponse): string[] {
    // Errores de validación de la API (400 con la lista de errores por campo)
    if (error.status === 400 && error.error?.errors) {
      return Object.values(error.error.errors as Record<string, string[]>).flat();
    }

    return ['No se ha podido guardar el quiz. Inténtalo de nuevo.'];
  }
}