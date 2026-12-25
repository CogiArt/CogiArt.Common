// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A long explanation text that can be collapsed: closed it shows only an arrow and its short title; open it shows the whole text
 * below, followed by any content placed inside the element (details that fold with the text). The text stays in the page while closed (hidden), so a field that names it in aria-describedby keeps its description. The
 * explanation starts closed until the owner opens it; then it stays open (ExplanationStateService, browser storage key
 * expandedExplanations). Next to the title sit the app's explanation extras (KC_EXPLANATION_EXTRAS, e.g. a speaker that reads the
 * text aloud and an icon that asks the app's assistant about the topic), given the topic, the text and the id of the text as
 * KcExplanationExtrasInputs; without extras the head holds only the title.
 * @param explanationId - The id of the text element and the key under which its open state is remembered; unique on the page
 * @param title - The translated short title shown while closed
 * @param text - The translated explanation text
 * @param explainTopic - The topic handed to the extras, null where no topic fits
 */
import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { KC_EXPLANATION_EXTRAS } from '../kc-tokens';
import { EXPLANATION_ICONS } from './explanation-icons.constants';
import { ExplanationStateService } from '../explanation-state/explanation-state.service';
import { KcExplanationExtrasInputs } from '../explanation-state/kc-explanation-extras-inputs.interface';

@Component({
  selector: 'kc-explanation',
  imports: [FaIconComponent, NgComponentOutlet],
  templateUrl: './kc-explanation.component.html',
  styleUrl: './kc-explanation.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcExplanationComponent {
  readonly explanationId = input.required<string>();
  readonly title = input.required<string>();
  readonly text = input.required<string>();
  readonly explainTopic = input.required<string | null>();

  private readonly state = inject(ExplanationStateService);

  protected readonly extras = inject(KC_EXPLANATION_EXTRAS, { optional: true });
  protected readonly icons = EXPLANATION_ICONS;
  protected readonly expanded = computed(() => this.state.isExpanded(this.explanationId()));
  protected readonly extrasInputs = computed((): Record<string, unknown> => {
    const inputs: KcExplanationExtrasInputs = { topic: this.explainTopic(), text: this.text(), describedBy: this.explanationId() };
    return { ...inputs };
  });

  protected toggle(): void {
    this.state.toggle(this.explanationId());
  }
}
