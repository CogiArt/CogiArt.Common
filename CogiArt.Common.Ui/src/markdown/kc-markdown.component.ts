// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows an answer of the assistant with its simple Markdown formatting: paragraphs, headings as bold lines, bulleted and
 * numbered lists (each number as written), rules, tables, bold, italic, inline code and code blocks (parseKcMarkdown). A table wider than its place scrolls on its own. Every piece of text goes into the page by
 * interpolation only, so HTML in an answer stays text and nothing becomes a link, an image or a script. While an answer streams
 * in, the blocks are read again on each piece and the elements are kept by position, so the text grows in place; a marker that is
 * not closed yet shows as text until its partner arrives. The template holds no white space between the elements, so the text
 * that is selected or copied is the answer without its markers. A link or image shows its address as plain text behind its text.
 * @param text - The answer as the model wrote it
 */
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { KcMarkdownScrollFocusDirective } from './kc-markdown-scroll-focus.directive';
import { parseKcMarkdown } from './kc-markdown.helper';

@Component({
  selector: 'kc-markdown',
  imports: [KcMarkdownScrollFocusDirective, NgTemplateOutlet],
  templateUrl: './kc-markdown.component.html',
  styleUrl: './kc-markdown.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcMarkdownComponent {
  readonly text = input.required<string>();

  protected readonly blocks = computed(() => parseKcMarkdown(this.text()));
}
