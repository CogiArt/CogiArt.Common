// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The sections page of the demo: kc-app-sections inside the app frame as the app "write" would show it, with a stand-in for the
 * client shell. It is the page the screenshot script (npm run sections-gallery) photographs.
 * @param params - The settings read from the address: theme, variant (rows, silent app, plain browser) and view (settings, profile)
 */
import { ChangeDetectionStrategy, Component, effect, inject, input, OnInit } from '@angular/core';
import { KcShellBridgeService } from '@cogiart/common/core';
import { KcAppFrameComponent, KcAppSectionsComponent, KcIconNotesComponent, KcPageTitleComponent, KcSectionHeaderComponent, KcSectionJumpService, KcSettingsCardComponent } from '@cogiart/common/frame';
import { AppearanceCardComponent } from '@cogiart/common/appearance/card';
import { ThemeService } from '@cogiart/common/theme';
import { DemoSectionsBridge } from './demo-sections-bridge.fake';
import { SectionsPageParams } from './sections-page-params.interface';

@Component({
  selector: 'demo-sections-page',
  imports: [KcAppFrameComponent, KcAppSectionsComponent, AppearanceCardComponent, KcPageTitleComponent, KcSectionHeaderComponent, KcSettingsCardComponent],
  providers: [DemoSectionsBridge, { provide: KcShellBridgeService, useExisting: DemoSectionsBridge }, KcSectionJumpService],
  templateUrl: './sections-page.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SectionsPageComponent implements OnInit {
  readonly params = input.required<SectionsPageParams>();

  private readonly bridge = inject(DemoSectionsBridge);
  private readonly theme = inject(ThemeService);

  protected readonly pages = [{ id: 'notes', path: '/notes', label: 'Notes', icon: KcIconNotesComponent }];
  protected readonly links = [{ id: 'source', label: 'Source code', href: 'https://example.org/source' }];

  constructor() {
    effect(() => this.theme.setTheme(this.params().theme));
  }

  ngOnInit(): void {
    this.bridge.show(this.params().variant);
  }
}
