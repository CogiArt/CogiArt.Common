// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Settings page of the demo, laid out like the profile page of the sister products: the headline, a section header in capitals
 * with a line below and the library's cards as tiles: the appearance card (theme and UI language) and, in the section "Speech", the
 * speech settings, the name list, the microphone test, the voice and the demo's own input bar that uses the headless speech input, and in the section "AI" the library's LLM
 * section (providers, models, model per task, sync log) and, in the section "AI tools", the card for the access tokens of external AI tools (MCP), in the section "Other apps" the connections and audit cards of the
 * McpClient area (other apps' MCP tools the demo may call), and in the section "Security" the authenticator card and the sign-in log of the Auth area. An error
 * text the library reports (a load or a save failed) is shown above the sections.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { AppearanceCardComponent } from '@cogiart/common/appearance/card';
import { KcSignInLogCardComponent, KcTotpCardComponent } from '@cogiart/common/auth';
import { KcDeviceCardComponent, KcDeviceEventsCardComponent } from '@cogiart/common/devices';
import { KcLlmSettingsSectionComponent } from '@cogiart/common/llm';
import { KcMcpTokenCardComponent } from '@cogiart/common/mcp';
import { KcMcpClientAuditCardComponent, KcMcpClientConnectionsCardComponent } from '@cogiart/common/mcp-client';
import {
  SpeechGlossaryCardComponent,
  SpeechMicrophoneTestCardComponent,
  SpeechSettingsCardComponent,
  SpeechVoiceCardComponent,
} from '@cogiart/common/speech';
import { DemoNotifier } from '../demo-notifier';
import { SpeechInputBarComponent } from '../speech-input-bar/speech-input-bar.component';

@Component({
  selector: 'demo-settings-page',
  imports: [
    TranslateModule,
    AppearanceCardComponent,
    SpeechSettingsCardComponent,
    SpeechGlossaryCardComponent,
    SpeechMicrophoneTestCardComponent,
    SpeechVoiceCardComponent,
    SpeechInputBarComponent,
    KcLlmSettingsSectionComponent,
    KcMcpTokenCardComponent,
    KcMcpClientConnectionsCardComponent,
    KcMcpClientAuditCardComponent,
    KcDeviceCardComponent,
    KcDeviceEventsCardComponent,
    KcTotpCardComponent,
    KcSignInLogCardComponent,
  ],
  templateUrl: './settings-page.component.html',
  styleUrl: './settings-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPageComponent {
  protected readonly message = inject(DemoNotifier).message;
}