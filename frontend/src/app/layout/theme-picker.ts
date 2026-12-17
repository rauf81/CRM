import { Component, inject } from '@angular/core';
import { THEMES, ThemeService } from '../core/theme';

@Component({
  selector: 'app-theme-picker',
  template: `
    <div class="flex items-center gap-1.5" role="group" aria-label="Choose theme">
      @for (t of themes; track t.id) {
        <button type="button" [title]="t.label" [attr.aria-label]="t.label" [attr.aria-pressed]="theme.current() === t.id"
                class="h-6 w-6 rounded-full border-2 transition"
                [style.background]="t.swatch"
                [class.border-primary]="theme.current() === t.id"
                [class.ring-2]="theme.current() === t.id"
                [class.ring-primary]="theme.current() === t.id"
                [class.border-white]="theme.current() !== t.id"
                (click)="theme.set(t.id)"></button>
      }
    </div>
  `,
})
export class ThemePicker {
  theme = inject(ThemeService);
  themes = THEMES;
}
