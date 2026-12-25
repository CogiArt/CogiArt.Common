// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Bar chart of a count per local calendar day: the oldest day left, today right and highlighted with its number above it. The bars are
 * scaled to the busiest day, have a rounded top and a title; a day with nothing is a thin line on the baseline. The first, the middle and
 * the last day are labelled. The drawing is for the eye; a visually hidden table gives the same numbers to screen readers.
 * @param days - The counts per day, the oldest first
 * @param todayKey - The local calendar day of today (yyyy-MM-dd)
 * @param language - The language of the interface, for the day labels
 * @param keys - The translation keys of the app
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcDayBar } from './kc-day-bar.interface';
import { KcDayChartKeys } from './kc-day-chart-keys.interface';
import { KC_DAY_CHART_GEOMETRY as G } from './kc-day-chart.constants';
import { KcDayCount } from './kc-day-count.interface';

const MIDDLE_DIVISOR = 2;
const SINGLE = 1;
const UTC_MIDNIGHT_SUFFIX = 'T00:00:00Z';

const titleKeyOf = (count: number, keys: KcDayChartKeys): string => {
  if (count === 0) return keys.none;
  return count === SINGLE ? keys.one : keys.many;
};

const roundedTopPath = (x: number, top: number, width: number): string => {
  const radius = Math.min(G.cornerRadius, G.baseline - top, width / MIDDLE_DIVISOR);
  return [
    `M${x},${G.baseline}`,
    `V${top + radius}`,
    `Q${x},${top} ${x + radius},${top}`,
    `H${x + width - radius}`,
    `Q${x + width},${top} ${x + width},${top + radius}`,
    `V${G.baseline}`,
    'Z',
  ].join(' ');
};

@Component({
  selector: 'kc-day-bar-chart',
  imports: [TranslateModule],
  templateUrl: './kc-day-bar-chart.component.html',
  styleUrl: './kc-day-bar-chart.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcDayBarChartComponent {
  readonly days = input.required<readonly KcDayCount[]>();
  readonly todayKey = input.required<string>();
  readonly language = input.required<string>();
  readonly keys = input.required<KcDayChartKeys>();

  protected readonly geometry = G;
  protected readonly viewBox = `0 0 ${G.width} ${G.height}`;

  protected readonly bars = computed<KcDayBar[]>(() => {
    const days = this.days();
    const format = new Intl.DateTimeFormat(this.language(), { day: '2-digit', month: '2-digit', timeZone: 'UTC' });
    const slot = (G.plotRight - G.plotLeft) / Math.max(days.length, SINGLE);
    const width = slot * G.barShare;
    const highest = Math.max(SINGLE, ...days.map((day) => day.count));
    const middle = Math.floor((days.length - SINGLE) / MIDDLE_DIVISOR);
    return days.map((day, index) => {
      const x = G.plotLeft + index * slot + (slot - width) / MIDDLE_DIVISOR;
      const height = day.count === 0 ? G.emptyBarHeight : (day.count / highest) * (G.baseline - G.plotTop);
      const top = G.baseline - height;
      return {
        dayKey: day.dayKey,
        count: day.count,
        today: day.dayKey === this.todayKey(),
        dateLabel: format.format(new Date(`${day.dayKey}${UTC_MIDNIGHT_SUFFIX}`)),
        titleKey: titleKeyOf(day.count, this.keys()),
        path: day.count === 0 ? '' : roundedTopPath(x, top, width),
        centreX: x + width / MIDDLE_DIVISOR,
        topY: top,
        axisLabel: index === 0 || index === middle || index === days.length - SINGLE,
        x,
        width,
        height,
      };
    });
  });
}
