// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Name and picture as they come from the linked app, read only, for the profile page of a linked app (under "for all apps").
 * Shows nothing while neither comes from a source.
 * @param status - The link status; null before the first answer
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { kcOnLinkedRefresh, KcLinkedSourceLinkComponent } from '../../core';
import { AppLinkStatus } from '../shared/app-link-status.interface';
import { DataAppLinkService } from '../shared/data-app-link.service';
import { KcLinkedPictureService } from '../shared/kc-linked-picture.service';

@Component({
  selector: 'kc-linked-profile-card',
  imports: [TranslateModule, KcLinkedSourceLinkComponent],
  templateUrl: './kc-linked-profile-card.component.html',
  styleUrl: './kc-linked-profile-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLinkedProfileCardComponent implements OnInit {
  private readonly api = inject(DataAppLinkService);
  protected readonly pictures = inject(KcLinkedPictureService);

  private readonly status = signal<AppLinkStatus | null>(null);
  protected readonly name = computed(() => this.status()?.profileName ?? null);
  protected readonly shown = computed(() => this.name() !== null || this.pictures.url() !== '');

  constructor() {
    kcOnLinkedRefresh(() => this.load());
  }

  ngOnInit(): void {
    this.load();
  }

  private load(): void {
    this.api.status().subscribe({
      next: (status) => {
        this.status.set(status);
        this.pictures.accept(status);
      },
      error: () => undefined,
    });
  }
}
