import { Component, input } from '@angular/core';

/** Orbita logo mark (inline SVG, no external assets). */
@Component({
  selector: 'app-logo',
  template: `
    <svg [attr.width]="size()" [attr.height]="size()" viewBox="0 0 40 40" role="img" aria-label="Orbita logo">
      <rect width="40" height="40" rx="11" [style.fill]="bg()" />
      <circle cx="20" cy="20" r="9" fill="none" [attr.stroke]="fg()" stroke-width="3.2"
              stroke-dasharray="40 17" stroke-linecap="round" transform="rotate(35 20 20)" />
      <circle cx="29" cy="14" r="3.2" fill="#FBBF24" />
    </svg>
  `,
})
export class Logo {
  size = input(32);
  bg = input('var(--color-primary)');
  fg = input('#FFFFFF');
}
