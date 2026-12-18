import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/auth';
import { PipelineStage } from '../core/models';

/** US-2.7: Admin-only pipeline builder. Won and Lost are locked (D-05); the API enforces this, not just the UI. */
@Component({
  selector: 'app-pipeline',
  imports: [FormsModule],
  template: `
    <h1 class="text-2xl font-semibold mb-2">Pipeline stages</h1>
    <p class="text-sm text-slate-500 mb-6">Add, rename, reorder and delete the stages deals move through. Won and Lost are fixed and always stay last.</p>

    @if (error()) { <p class="error mb-3">{{ error() }}</p> }

    <section class="card overflow-x-auto max-w-3xl">
      <table class="min-w-full">
        <thead>
          <tr><th class="th w-12">#</th><th class="th">Stage</th><th class="th text-right">Deals</th><th class="th text-right">Actions</th></tr>
        </thead>
        <tbody class="divide-y divide-slate-100">
          @for (s of middle(); track s.id; let i = $index; let first = $first; let last = $last) {
            <tr>
              <td class="td text-slate-400">{{ i + 1 }}</td>
              <td class="td">
                @if (editingId() === s.id) {
                  <form class="flex gap-2" (ngSubmit)="saveRename(s)">
                    <input class="input py-1" name="editName" maxlength="50" [(ngModel)]="editName" autofocus />
                    <button class="btn-primary" [disabled]="!editName.trim()">Save</button>
                    <button type="button" class="btn-secondary" (click)="editingId.set(null)">Cancel</button>
                  </form>
                } @else { <span class="font-medium">{{ s.name }}</span> }
              </td>
              <td class="td text-right">{{ s.dealCount }}</td>
              <td class="td text-right whitespace-nowrap">
                <button class="btn-secondary" [disabled]="first" (click)="move(s, -1)" aria-label="Move up">↑</button>
                <button class="btn-secondary ml-1" [disabled]="last" (click)="move(s, 1)" aria-label="Move down">↓</button>
                <button class="btn-secondary ml-1" (click)="startRename(s)">Rename</button>
                <button class="btn-danger ml-1" [disabled]="s.dealCount > 0" [title]="s.dealCount > 0 ? 'Move its deals to another stage first' : 'Delete stage'" (click)="remove(s)">Delete</button>
              </td>
            </tr>
          }
          @for (s of locked(); track s.id) {
            <tr class="bg-slate-50">
              <td class="td text-slate-400">🔒</td>
              <td class="td"><span class="font-medium" [class]="s.name === 'Won' ? 'text-success' : 'text-danger'">{{ s.name }}</span>
                <span class="badge bg-slate-100 text-slate-600 ml-2">System stage</span></td>
              <td class="td text-right">{{ s.dealCount }}</td>
              <td class="td text-right text-xs text-slate-400">Cannot be renamed, moved or deleted</td>
            </tr>
          }
        </tbody>
      </table>

      <form class="flex gap-2 border-t border-slate-200 p-4" (ngSubmit)="add()">
        <input class="input" name="newName" maxlength="50" placeholder="New stage name" [(ngModel)]="newName" />
        <button class="btn-primary whitespace-nowrap" [disabled]="!newName.trim()">+ Add stage</button>
      </form>
    </section>
  `,
})
export class PipelinePage implements OnInit {
  private api = inject(ApiService);

  stages = signal<PipelineStage[]>([]);
  middle = computed(() => this.stages().filter(s => !s.isSystemLocked));
  locked = computed(() => this.stages().filter(s => s.isSystemLocked));
  error = signal('');
  editingId = signal<number | null>(null);
  editName = '';
  newName = '';

  ngOnInit() { this.load(); }
  load() { this.api.pipelineStages().subscribe({ next: s => this.stages.set(s), error: e => this.error.set(errorMessage(e)) }); }

  add() {
    this.error.set('');
    const name = this.newName.trim();
    if (!name) return;
    this.api.addStage(name).subscribe({
      next: () => { this.newName = ''; this.load(); },
      error: e => this.error.set(errorMessage(e)),
    });
  }

  startRename(s: PipelineStage) { this.error.set(''); this.editName = s.name; this.editingId.set(s.id); }

  saveRename(s: PipelineStage) {
    const name = this.editName.trim();
    if (!name) return;
    this.api.renameStage(s.id, name).subscribe({
      next: () => { this.editingId.set(null); this.load(); },
      error: e => this.error.set(errorMessage(e)),
    });
  }

  move(s: PipelineStage, dir: -1 | 1) {
    this.error.set('');
    const ids = this.middle().map(x => x.id);
    const i = ids.indexOf(s.id);
    const j = i + dir;
    if (j < 0 || j >= ids.length) return;
    [ids[i], ids[j]] = [ids[j], ids[i]];
    this.api.reorderStages(ids).subscribe({
      next: list => this.stages.set(list),
      error: e => this.error.set(errorMessage(e)),
    });
  }

  remove(s: PipelineStage) {
    this.error.set('');
    if (!confirm(`Delete the stage “${s.name}”? This cannot be undone.`)) return;
    this.api.deleteStage(s.id).subscribe({
      next: () => this.load(),
      error: e => { this.error.set(errorMessage(e)); this.load(); },
    });
  }
}
