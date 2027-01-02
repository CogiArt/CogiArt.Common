# Changelog

Changes an app has to know about when it raises its version of CogiArt.Common.

## Unreleased (values an app gets only to replace them)

- **Api:** the house gives an app the street, the postcode, the phone or the names for replacing only: `MaskKinds` of a `KcAboutMeRecipient`. They travel in
  a section of their own; the kinds themselves stay refused. `GET api/about-me` names these apps in `maskRecipients`.
- **Api:** nothing goes out before the owner allows it at the connection: `POST` and `DELETE api/app-link/clients/{clientId}/masking`, a right of its own that no
  code, pairing or connection made before brings. Giving it and taking it away ask for the proof, whatever page the request comes from.
- **Api:** an app takes them with `AddCogiArtCommonHouseMaskValues()` beside `AddCogiArtCommonLlmMasking`. Only the masking holds them, in memory: no database, no log and
  no public member of the library holds one. A value given once counts until the app restarts, also after a change on the card; taking the right away or
  ending the link forgets all with the next answer, at most a minute later. The app notes in `app_link_shared_section`, as an empty row, that it had the right: only then
  a house it never read since its start makes the request fail. A house from before this gives none and holds nothing up.
- **Api:** the right names the kinds the owner confirmed: `POST` takes the list the page showed (`kinds`) and answers 409 `appLinkMaskKindsChanged` unless it is the current one. A kind an update adds to `MaskKinds` waits for a new confirmation (`unconfirmedMaskKinds` at the connection).
- **Api:** a street is recognised also with the word for its number (Nr. 7, no 7, n. 7), a given postcode also as it is spoken or with
  spaces between its figures, and a given value with ss as well as with ß.
- **Api:** a code nobody gave out is withheld also in another form or cut short (Xname 0099, XNAME-99); until now it stayed and was only counted.
- **Api:** a name's code with a capital for a word the name does not have (XNAME-0001C of two words) is such a code too.
- **Api:** a word a model writes onto a code (XNAME-0001Office) stays whole; its first letter is no longer read as the letter for a word of the name.
- **Api:** a name's code without its letter (XNAME-0001 where XNAME-0001A went out) stands for the whole name, if no letter or figure follows it.
- **Api:** a house the reader of the details just found away is not waited for a second time by the masking.
- **Api:** until a house answered for the first time, a failed question for the details counts for five seconds instead of sixty.
- **Ui:** `<kc-app-link-clients-card>` has the tick for it at each connection of a listed app. Inside a frame it tells on or off, with a button that opens the
  protected window `app-mask` (`<kc-app-mask-window-step>`, reference `on-` or `off-` and the connection); a server whose pages the frame shows adds that kind. Both directions ask for the proof there. `<kc-about-me-card>` says at each kind which app gets it only for replacing.
- **Api:** a house that refuses the link (401 or 403), as after the owner ended the connection there, counts as an answer without details and no longer as
  `Unreachable`; an app that keeps the last details through an outage drops them then.
- **Ui:** the proof dialog keeps its buttons in sight in a low window; only its text scrolls, as in every other dialog.

## Unreleased (what a masked answer tells the app)

- **Api:** `LlmMaskValue.WholeOnly` keeps a name from being found by its single words: a company, or a name of everyday words.
- **Api:** `LLMProviderResponse.ValuesUnknown` tells that a request was not sent because the values to replace are not known yet, so an app names that reason
  and not a failed model.
- **Api:** `LLMProviderResponse.UnknownPseudonyms` counts the codes in the content that stand for nothing: an app that reads the content as data takes
  such an answer as unusable. `MaskedInMessage` counts the values replaced in the message and the history: an app that asks a model whether
  a text is personal takes any count above 0 as yes, because the model saw codes only.

## Unreleased (only codes of the request come back)

- **Api:** a masked model call puts back only what this very request replaced. A code for another known value, whoever wrote it into a text, counts like an
  invented one: it is withheld, and a tool call with it is marked `IsRejectedUnknownPseudonym`.

## Unreleased (a postcode is no amount)

- **Api:** a postcode an app gives as a value (`LlmMaskKind.Address`, digits only) is not replaced right beside a currency, with two decimals or behind
  «in the year», so a model can go on reckoning with an amount. In every doubt it is replaced.

## Unreleased (undo after a save in two steps)

- **Ui:** `<kc-about-me-card>` takes its undo away once more of the suggestion is saved than the click stored, because it would take back only a part.

## Unreleased (a release names its build)

- **Server scripts:** `build-release.sh` fills `src/build-info.ts` of a web UI that has one: `BUILD_INFO_VALUE` with the `version` of the release and the whole
  commit as `buildKey`. An app that links to its source code from it links to the commit, because these builds have no tag.

## Unreleased (small points after the one click)

- **Ui:** in a frame outside that draws the input bar the page is lower by that bar, so no page shows a second scrollbar any more.
- **Ui:** the blue of a command without a role (`--primaryActionColor`, `--primaryActionHoverColor`) is darker, its edge and its outline form take the
  link colour, and the red buttons take the new `--kcDangerFill`, `--kcDangerHover` and `--kcDangerMark`: their words keep 4.5:1 in every theme. Nothing
  in the library draws with `--standartRedColor` or `--dangerActionColor` any more; a red command under the pointer brings its own ground. An
  app with themes of its own has to define `--colorInvalid` and sets the two blues itself.
- **Ui:** in a narrow window the field of the bar takes a line of its own above the commands before it gets narrower than 160px; `--kcOuterBarHeight` grows with it.
  Not in the one-row bar window of the client.
- **Ui:** in the dark themes an entry of any menu stays readable under the pointer (`--standartHoverBackground`, one rule for `.dropdown-menu` and `.selector-dropdown-menu`), and the sign of a passed
  microphone check is a readable green. An app with themes of its own sets `--standartHoverBackground` in its dark ones.
- **Ui:** `<kc-about-me-card>` also leaves a suggested address out without `save` where other details of an address stand, and saves a pastime on the
  click that was deleted elsewhere while the card stood open. A suggested address is read again before it is saved (one more `GET`).

## Unreleased (personal values are replaced on the way to a cloud model)

- **Api:** new switch `AddCogiArtCommonLlmMasking<TSource>()`; without this call nothing changes. With it every model the provider factory
  resolves gets codes (`XNAME-0001`, `XMAIL-0001` …) in place of names, mail and web addresses, phone, IBAN, AHV and other long numbers, streets
  (where recognisable) and marked postcodes, in all texts of a request, in the description of a tool and in the texts of its parameter schema. The answer and the
  arguments of a tool call have the values again before the app sees them. Nothing is stored; the codes are made anew for each request.
- **Api:** `TSource` is an `ILlmMaskValueSource`, one instance for the whole app, read at every call. It gives the app's own values (`LlmMaskValue`)
  always in the same order, an empty list when values of a fixed shape are enough, and null when it does not know them now: the request
  is then answered as failed and not sent.
- **Api:** before an app switches it on: run no tool call with `IsRejectedUnknownPseudonym` (it holds a code nobody gave out, now `[…]`, or one
  in another form or cut short, which stays as the model wrote it); a masked
  model does not stream and takes no image. `ConfiguredLlm.IsMasked` tells which models it applies to.
- **Api:** a model that answers on this machine or in the own network is not masked. Private and tailnet addresses and local names (`.local`, `.lan`,
  `.home`, `.internal`, `.localdomain`, `.fritz.box`) are the own network here; Auditus has a stricter rule of its own, where a tailnet address and
  every suffix but `.local` (and the name `host.docker.internal`) counts as cloud. A model whose id ends in "cloud" is never local,
  and neither is a single word with a point behind it (`https://ai./`). The speech correction uses this same rule also in an app without the switch:
  for such a model the speech settings now name the cloud service.

## Unreleased (first and last name, one field for hobbies and interests)

- **Api:** new `AboutMeKind.FirstName` and `LastName` (`firstName`, `lastName`, one value each, 60 characters, sections `me-first-name` and
  `me-last-name`). They never stand in the text for a model (`AboutMePrompt`). A house has to name its recipients for both.
- **Api:** hobbies and interests are one field. `GET` of the details gives stored interests as `hobby`, without doubles, up to 40 rows of 120 characters (60 before); changing,
  deleting or deleting all reaches the old row too. `interest` is no longer saved (400). Its section stays but
  gives nothing: an older app that still asks gets "not granted" from a house that names no recipient for it, and else an empty answer. No migration, the stored rows keep their kind.
- **Api:** a section the house does not know (404) counts as empty and no longer makes all details unreachable, as long as the
  house answered another one in the same round. Raise the house first all the same.
- **Ui:** an address that is not saved on the click, because other details of an address stand there, no longer fills the fields either.
- **Ui:** `KcAboutMeSuggestion` has `firstName`, `lastName` and `streetUnclear`, and no `interest` any more. With `streetUnclear: true` the card says
  that it did not understand the street for sure; hand on only that yes, never the words. A frame that rebuilds the suggestion has to let the
  three through.
- **Api/Ui:** `KcConfirmation` takes optional `Details` (technical, plain text, in a field of its own, part of the tag) and `DetailsOpen`.
- **Ui:** the path of a page of `kc-app-frame` may carry a query.
- **Ui:** the card says when a suggested address was left out because another town is stored, and keeps what is typed while it saves.

## Unreleased (one click saves the details of a conversation)

- **Ui:** `KcAboutMeSuggestion` has `save` and `street`. With `save: true` `<kc-about-me-card>` saves the values at once into the fields that
  are empty in the store, names what the server confirmed and offers to undo exactly that. Set it only after the person clicked a button that
  says it saves, never because an address was opened, and hand a new object over for each click: one object is saved once, in whichever
  card. Another value already stored stays, and an address is saved only where no other part of one is there. Without `save` nothing changes. A frame that rebuilds the suggestion has to let both
  fields through.
- **Ui:** the fields of `<kc-about-me-card>` stand on three tabs (person, address, work and leisure) with one save and one undo for all.
  A tab with something unsaved, suggested or refused carries a sign and a word; a save that fails at a field opens its tab and puts the
  focus there. Every field stays in the document, so the ids are unchanged, but the fields of the other tabs are hidden.
- **Ui:** the address form is labelled by its choices, and the card says that empty fields are optional.
## Unreleased (a partner's tool stays accepted when only its description changed)

- **Api:** new `KcMcpClientAppPartner.KeepsOnTextChange` (off). Where it is on, a tool accepted on a connection the setup made stays
  accepted, with its policy, when a new listing differs only in its description; title, schemas and hints still wait for the owner, and
  so does every other connection. The new text reaches the model unread. New audit kind `ToolTextKept` (15), no migration.
- **Ui:** new optional input `reveal` of `kc-mcp-client-connections-card`: the id of a connection whose tools open by themselves, for a
  link that leads straight to them. Nothing to do in an app.

## Unreleased (a hidden bar does not listen to the space bar)

- **Ui:** holding the space bar outside a field (`kcBarField`, `kcHoldToTalk`) talks only while that field is on the screen. Before, a
  bar a page had hidden, for example the one of an app on the house settings, still started a recording nobody could see. A press
  there keeps its normal effect, such as scrolling. Nothing to do in an app; an app that hides the field on purpose and wants the key
  to talk all the same has to keep it rendered and visible.
- **Ui:** a recording that starts or runs in a bar that is no longer on the screen ends within about a second, as in a folded bar: what
  was said is recognised and stays unsent in the field. `SpeechInputController.endForHiddenBar()` is public now; an object an app puts
  in the place of that controller in `kc-bar` needs it too. A bar a frame draws looks for itself and tells the app with the new
  command `barHidden`.
- **Ui:** a conversation mode ends the same way when its bar is no longer on the screen, also while it waits for the answer or reads it:
  with the message of a folded bar, and nothing that was not sent yet is sent. Work the app already does is not stopped.
- **Ui:** the listening for a speech interruption ends the same way when its bar is no longer on the screen; the answer is still read.
  It listens again only once the bar is shown (`SpeechInputController.barShown()`, frame command `barShown`).
- **Ui:** where a frame draws the bar (today only the house behind the switch `home.one-bar`), the field of the frame and the unseen
  one of the app both listen. Both fixes work only when the house AND the app have this version.

## Unreleased (secrets leave the page when the session ends)

- **Ui:** when the session ends, `kc-totp-card` drops an unconfirmed secret with its QR code and the typed code at once, `kc-step-up-form`
  and the own proof dialog drop the typed password and code. Before, they stayed on screen until the sign-in page was loaded, and for
  good when it could not be loaded. New recovery codes stay as before: they are valid already and shown only once.
- **Ui:** new `kcForgetOnSessionEnd(holds, forget)` (entry auth) for a component of an app that shows such values itself.
- Ended means signed out or a set-up is needed. When `state()` becomes null after a sign-out without an answer, the values go once; what
  is typed or answered after that stays, because the session may still live. A state that could not be read again drops nothing. An app that puts its own service in the place of `SessionStateService` must likewise keep the last state then.

## Unreleased (signing out no longer waits forever)

- **Ui:** `KcShellSignOutService` waits at most five seconds for the call that ends the session. Without an answer `signOut()` returns
  false, and after a sign-out elsewhere the usual retries run. The call is not cut off, so the server may still end the session.
- **Ui:** after such a sign-out nothing is asked silently, also not when the window gets the focus, until the person signs in.
- **Ui:** `SessionStateService.signOut()` waits as long for the sign-out and then for the state. When the state cannot be read after a
  sign-out, `state()` is null instead of the old one, and the observable emits null and completes.
- An app that shows a text when `signOut()` returns false should not claim that the person is still signed in: they may be.

## Unreleased (an app can ask whether its words were played)

- **Ui:** `SpeechOutputController.whenHeard()`, asked right after words were handed over, says once how they ended: `played` (every
  sentence ran to its end), `stopped` or `unheard` (nothing handed over, audio closed, no or unusable sound, the voice failed). It cannot
  know about a muted device. An app that does not call it has nothing to do.
- **Ui:** changed for every app: when the browser keeps the audio closed, speaking ends two seconds after the first piece was started.
  Before, `speaking()` stayed true until something else stopped the voice, the conversation mode kept its microphone closed, and the
  words could start at some later click. An interruption after the audio ran is waited out as before.

## Unreleased (words can be added to what is being read aloud)

- **Ui:** `SpeechOutputController.append(text)` says words after the text that is read, instead of replacing it, also while
  `readAutomatically` still waits for the audio. It returns false and adds nothing when nothing speaks; the app then reads as before.
  Whatever ends the speech drops the added words too. An app that does not call it changes in nothing.

## Unreleased (a long outcome in the list of tool calls wraps)

- **Ui:** in the card of tool calls and changes, an outcome longer than the card wraps instead of running over its edge.
  Nothing to do in an app.

## Unreleased (one plain word for the key of a tool)

- **Ui:** the cards and confirmations of access keys say «access key» (en), «clé d’autorisation» (fr) and «chiave di accesso» (it)
  instead of token, as German already does. Only shown texts changed: keys, fields and routes keep their names.
- An app whose own texts name such a key or quote one of these buttons (for example «Replace access key») should use the same word.

## Unreleased (more fields of the «About me» card can be suggested)

- **Ui:** `KcAboutMeSuggestion` takes `occupation`, `hobby`, `interest` and `workPlace`, each an optional text.
- **Ui:** the card shows a suggested hobby or interest in the empty open row, marked and not saved, only while no row of that kind is
  stored; removing the stored row does not bring the same suggestion back. Phone numbers and children are never suggested.
- A house that passes suggestions on has to let the four new keys through.

## Unreleased (an app that hangs while it loads no longer holds up the next one)

- **Ui:** `KcAppLoaderService` runs only the main modules one after another; the index document before and the mount after no longer
  wait for the app before. Two apps may therefore start at the same time. A main module whose download never ends still holds up the
  next app. The global stylesheets keep the order the apps were asked for.
- **Ui:** an app that has run before is mounted without a turn, also while the main module of another app does not come.
- **Ui:** an app that fails to load takes its stylesheets out of the page again.
- **Ui:** `KcAppLoaderService.load` takes an optional `AbortSignal`. Aborted, it takes the stylesheets of that load out of the page and
  mounts the app no more; a mount that has begun may still end, and the caller then destroys the app. Without a signal nothing changes.

## Unreleased (a click on «Sign in» while the sign-in cannot be reached)

- **Ui:** where the client reports the sign-in as unavailable, a click on «Sign in» now ends with the sentence that the sign-in
  cannot be reached, as when the app's server says so. Silent tries are unchanged.
  No new texts, nothing to do in an app.

## Unreleased (the connections card keeps focus and place)

- **Ui:** during a test or a refresh of the tools the pressed command says that it is unavailable (`aria-disabled`) instead of being
  `disabled`, so it keeps the focus. A test that looks for `disabled` during a check has to ask for `aria-disabled`.
- **Ui:** when opening the tools of one connection closes the list of another above it, the pressed command stays where it is.

## Unreleased (an app that is shown inside another app's page and follows it)

- **Ui:** the frame's start of an app takes an optional `followsPage`. A quiet app mounted with it follows the theme and language of the page.
  Left out, everything stays as it was: a quiet app owns them, every other app follows them. The app needs this version too.

## Unreleased (the events that matter in a list of their own)

- **Api:** `POST api/session/events` also answers `important`, the newest 50 succeeded events that matter (see the README).
  `items` and `totalCount` are unchanged. No migration.
- **Api:** `ISignInEventRepository` has two new members, `ListImportantAsync` and `HasRecentResetAsync`; `SignInEventItemPage` takes
  `Important`.
- **Api:** `GET api/session/events/reset` finds the reset by its kind and says true until 20 succeeded rows followed it (before: while
  it was among the newest 20 rows).
- **Api:** a notice closed for a newer one writes its sign-in log row, for the kinds connected to the house, house credentials
  changed, house connection ended, shorter keeping time and emergency link.
- **Ui:** the sign-in log card shows the events that matter above all entries. New texts `auth.log.important.title`,
  `auth.log.important.hint` and `auth.log.all.title`.

## Unreleased (plainer German wording)

- **Ui:** German texts say «Zugangsschlüssel» for an access token, «Kennung» for a provider ID, «Server» instead of «Host» and name the
  authenticator app in full. Keys and stored values are unchanged.
- **Ui:** the three speech texts no longer name a daily limit (an app without a token budget has none) and say that a paid provider uses up
  credit; the AI-correction hint no longer claims that names are masked, which the library's own model does not do. de, en, fr, it. An app
  with a budget or with masking says so in its own texts under the same keys.
- **Ui:** the theme with the stored value `klacks` is now labelled «Petrol» (en Teal, fr Bleu canard, it Ottanio). Colours unchanged.

## Unreleased (conversation mode, two small faults)

- **Ui:** while a conversation runs, a failed question for the speech status is asked twice more, one second apart, before the mode
  ends and says why.
- **Ui:** a conversation that is started while a voice still speaks opens the microphone after the reopen delay instead of at once.

## Unreleased (one readable colour for text links)

- **Ui:** every colour theme declares `--bs-link-color` and `--bs-link-hover-color` (hex and `-rgb`), at least 4.5:1 on the card, the
  page and the sub-cards. The `klacks` theme keeps its values. An app drops its own `color: var(--colorInfo)` on links in the same
  change that raises the library; without the raise its links would fall back to Bootstrap's blue, which is hard to read on dark.
- **Ui:** a hovered or focused page number of `.pagination` stands on the page background of the theme instead of Bootstrap's near white.

## Unreleased (daily count of model calls)

- **Api:** an app can count its model calls per day. Off by default: without `Llm.CountDailyUsage` nothing changes and no migration
  is needed. With it, add `CogiArtCommonAreas.LlmDailyUsage` and a migration. See the README, "Daily count of model calls".
- **Api:** new route `GET api/llm/usage/today` (kind Read), mapped by `MapCogiArtCommonLlm` whether the app counts or not. An app
  that lists the library's routes adds it. It is open to a recovery-restricted session, like the other reads
  of this area: an app's list of those routes adds it too.
- **Api:** `CogiArtCommonModelCheck.Mismatches` has a new optional parameter `llmDailyUsageEnabled`; `LlmProviderFactory` two new
  optional constructor parameters.
- **Ui:** the card "Model per task" and its framed form show today's count while the app counts. New texts `ai-settings.usage.*`.
  Specs of an app that render the AI settings see one more request, `GET api/llm/usage/today`.

## Unreleased (one more question before a call is sent)

- **Api:** right before `tools/call` the MCP client reads connection and tool from the store once more. A connection or tool that is
  switched off, changed or deleted by then ends the call with the existing refusal, and nothing is sent. No migration.
- **Api:** `McpClientRemoteFailure` has a new value, `Withheld`.
- **Api:** a log row of a call names its connection by id only while that connection is stored; the name stays either way.

## Unreleased (emergency link notice on the own page, the voice in the settings card)

- **Api:** `POST api/app-link/sign-in/once/notices/{id}/seen` moved from the ordinary writing routes to the steps of the app's own page.
  An app that lists the ordinary writing routes takes it out of its list. No effect without `Hosting.FrameOrigins`.
- **Ui:** in an app that only holds the speech settings, the speech settings card offers the voice of the spoken replies. New texts
  `settings.speech.voice-shared-hint` and `auth.step-up.after.voice`.
- **Ui:** inside a frame the voice card of managed settings points to the shared settings (`settings.speech.voice-managed-framed`) and
  shows no link to the linked app. Raise the app that holds the settings first: before that it has no field for the voice.
- **Ui:** the protected window takes the voice as a speech setting of its own (`settings.speech.step-voice`).

## Unreleased (a read notice stays in the sign-in log)

- **Api:** marking a notice as seen writes a sign-in log row where its event wrote none: kind 10100 plus the notice kind, and for a
  shorter time for keeping conversations 11000 plus the chosen days, dated when the event happened. An app without the sign-in log
  writes none. No migration. `OwnerNoticeStore` also takes the options.
- **Api:** a shorter keeping time is logged with its days when its notice is closed, in the same transaction.
- **Ui:** the sign-in log card names these rows in the four languages.
- **Ui:** the card shows these rows without an outcome and without a device line; a device or an address a row carries is shown.

## Unreleased (the core of a conversation mode)

- **UI:** new `KcConversationController` with `KC_CONVERSATION_HOST` in `@cogiart/common/speech`: a talk back and forth with the app, off
  until an app offers it. What an app has to do is in the README, "UI conversation mode". Dictation and reading aloud stay as they were.
- **UI:** `KcBarOrigin` has a fourth value, `Heard`: recognised and sent by the conversation mode, read by nobody before. A
  `Record<KcBarOrigin, ...>` or an exhaustive `switch` of an app no longer compiles until it says what `Heard` means there. It never
  switches the app or the role and goes to the desktop client as `Foreign`.
- **API:** `GET api/speech/status` carries `localRecognition: true` while recordings go to the configured speech service. It is missing with a
  cloud model; the conversation mode then does not start.
- **API:** `POST api/speech/transcribe` takes `localOnly=true`: with a chosen cloud model it answers 409 with the new kind `LocalOnly`
  (`SpeechFailureKind`, 15) and sends the recording nowhere. Only the conversation mode asks for it. `SpeechTranscriptionService.TranscribeAsync`
  has the new parameter `localOnly` before the cancellation token.
- **UI:** `SpeechPlaybackQueueService.prime()` resumes an open audio that was interrupted meanwhile.
- **UI:** new `SpeechInputController.microphoneLocked` and `AudioCaptureService.attempt()`; a fake of either needs them only where the
  conversation mode runs. A recording that begins while the audio of an older one is still opening is no longer ended by it.

## Unreleased (proof for a shorter time, the notices window, notices about the access)

- **Breaking, the house only:** `IOwnerConversationRetentionStore.SetAsync(days, proven, cancellationToken)` takes whether the
  request may shorten and answers a `ConversationRetentionChange`. Where `Auth.OwnProofPerAction` is set, a shorter time takes
  password and code in that very request; a longer one and taking a waiting value back stay free.
- **Api:** `GET api/conversation-retention` also says `proofPerChange`.
- **Ui:** the retention card asks in the one proof window where a change takes its own proof, elsewhere in its confirm dialog.
  `kc-retention-window-step` reads first: it sends nothing where the time is not shorter than the one in force.
- **The house with owner notices:** new notice kinds `PasswordChanged` (11), `AuthenticatorChanged` (12), `RecoveryCodesRenewed`
  (13), `EmergencyLinkCreated` (14) and `EmergencyLinkUsed` (15); their name counts how often it happened; no migration.
- **Ui:** `<kc-owner-notices [inWindow]="true" />` is the content of a small window for the notices: a plain list, the button
  below it works after a second. New texts, `auth.notices.window-title` among them.

## Unreleased (how long conversations are kept is one setting)

**Breaking:** `KcConversationRetention.Days` and `KcConversationRetention.ExpiredAtOrBefore` are removed. The owner chooses 5, 30,
92 (default), 180 or 365 days in the house, for all linked apps.

- **Every app:** take `IConversationRetention` (singleton, registered by `AddCogiArtCommon`). `Days` for texts and pages,
  `ExpiredAtOrBefore(now)` for hiding, `await ExpiredAtOrBeforeFreshAsync(now, ...)` for whatever removes anything.
  **A null means: delete nothing, expire nothing.** In the app's tests: `FixedConversationRetention`.
- **The house only:** `options.ConversationRetention.Enabled = true`, `CogiArtCommonAreas.ConversationRetention`, a migration
  (table `owner_conversation_retention`), `app.MapCogiArtCommonConversationRetention(...)` and
  `<kc-conversation-retention-card />`. A linked app needs no migration.
- **A sign-in-only app:** to follow the house, `services.AddCogiArtCommonKeptConversationRetention<TStore>()` with an
  `IKeptConversationRetention` over a table of its own (a migration). Without it, it keeps 92 days.
- **The house with owner notices:** a shortening that starts to wait is told as the new notice kind
  `ConversationRetentionShortened` (10); no migration.
- `AppLinkSectionFetchResult` has a third member, `NotKnown` (its `Deconstruct` changed with it).
- **A deletion run of an app that follows a house** shortens only by a value the house confirms in that run, and only once its
  link has answered for 24 hours; while the house cannot be heard it deletes by 365 days. `ExpiredAtOrBefore` is for hiding
  only: whatever removes anything, memory included, takes `ExpiredAtOrBeforeFreshAsync`. The rules are in the README.
- **WARNING:** going back to an older version deletes conversations older than 5 days again (the older version with a fixed 5),
  or older than 92 days if the setting was longer.

## Unreleased (sign-in log by post)

- **Api:** the sign-in log is read by `POST api/session/events` and answers with the newest 200 entries, without pages;
  `GET api/session/events/reset` says whether a recent entry is a reset. With `Auth.OwnProofPerAction` the log takes password and
  code, adding a model and every change at a model that sends content somewhere new take the own proof, with or without the mark
  of a window.
- **Ui:** the sign-in log card reads when its button is pressed, or at once with `atOnce`; `DataAuthService.events()` takes no
  page. New `resetStands()` and `kcLockedMinutes`; the i18n keys `auth.log.newer`, `auth.log.older` and `auth.log.page` are gone.
- **Api:** switching a provider off and renaming it are written to the sign-in log. A change that would switch on a provider that was
  switched off after the request was checked answers 409 and stores nothing.
- **Ui:** beside a window (`windowAt`) the providers card switches a provider off on the card, sending `{ isEnabled: false }`; the
  sign-in log card emits `givenUp` when the proof is given up; the model window step emits `saved` before it shows what came of a save.

## Unreleased (conversations live 92 days)

- **Api:** `KcConversationRetention.Days` is 92 instead of 5. Nothing to change in an app (superseded: the constant is removed,
  see the entry above). **Going back to an older version deletes
  every conversation older than 5 days again,** at the app's next start or its next daily run.

## Unreleased (a number at a page)

- **UI:** `KcFramePage` has the optional `count`, a whole number, shown at the page's icon in the rail and said in its name; 0 or
  missing shows nothing, above 99 shows "99+". Inside a frame around several apps it is part of the report to that frame, which takes
  0 to 999 (a larger count is reported as 999) and shows it once it carries this version; an older frame ignores it. The report to the
  desktop app is unchanged, so the client's own navigation shows no count. Nothing to change in an app that passes none.

## Unreleased (details about the owner)

- **An open question no longer counts as unsaved:** another app can be opened while `awaitingAnswer` is true and nothing was
  typed. No update check of the document loads the page again then, in a frame the checks of the other apps included.
- **A save that broke off:** the card sends what was stored no second time and keeps the rest typed.
- **Explanations:** the folded text and the content below it have the same size, indent and spacing.
- **Details that could not be read:** `AboutMeDetails.Unreachable` is also true when the house answers without a readable answer,
  and stays true for the 60 seconds the answer is kept; `AboutMePrompt.Write` then returns an empty text.
- **The card:** two sentences on top, the rest folded away; apps without a noted connection are named once; a kind no app is
  named for is left out unless something is stored in it; a save that did not arrive no longer asks to check the values.
- **Later additions:** the view lists as `unlinked` the listed apps no connection in use is noted for, and the card says so at
  their kinds. `AboutMeDetails.Unreachable` tells a missing value from an unreachable source. `KcConfirmResult.Unavailable`
  (503) says that a yes did nothing because something needed for it cannot be reached.
- **Source:** new area `CogiArtCommonAreas.AboutMe` with `options.AboutMe.Enabled` (table `owner_about_me`, one row per fact, so the
  app needs a migration; a new kind needs none) and `app.MapCogiArtCommonAboutMe(...)`. All kinds are optional and limited in length:
  call name, form of address, gender, year of birth, street, postal code, home town, country, phone numbers (several, each with a
  short label), work place, occupation, marital status, children, hobbies, interests and a short other text. Every row can be changed
  and deleted on its own. The source offers one link section per kind (`me-...`); the right of the `profile` section covers them, so
  existing links need no new code. They are mapped only when the app registers `IOwnerAboutMeReader`.
  `options.AboutMe.Recipients` lists the apps and the kinds each gets: the card says it at each kind and the source hands out nothing
  else. A connection belongs to an app by the mark the source notes when the connection is made (table `owner_about_me_app`): from the
  app name in a pairing command (`PairingNames`), or from the owner's choice when creating a code (`appKind`, offered by the list of
  connections as `appChoices`). A connection without a mark gets nothing, the form of address included, so connections
  made before need pairing again. Writing and deleting need a full owner session and the app's own request mark; the
  card shows when the details were last changed.
  A chosen app is named in the confirmation of a new code and with the new code, the list of connections shows the mark
  (`aboutMeApp`), and ending a connection removes it.
- **UI:** `<kc-about-me-card [notes]="..."/>` from `@cogiart/common/app-link` (the profile page of the source); texts
  `app-link.about-me.*`.
- **Linked app:** `services.AddCogiArtCommonAboutMeReader(kinds...)` and `IAboutMeReader.ReadAsync(fresh, ...)` ask the source live,
  keep the answer 60 seconds in memory and never in a database; a source that is down or too old gives empty details, and an app
  ignores a kind it does not ask for. `AboutMePrompt.Write` makes the block for the instructions of an AI call: a fixed sentence for
  the form of address, one that asks for neutral language while no gender is stated (so it is never empty then), everything typed
  framed as data, never the street, the postal code or a phone number.

## Unreleased (readable names beside a tool answer)

- **API:** `McpClientCallResult` has the new property `ReadableNames`: the object a server put under `_meta`
  `cogiart.com/readable-names`, placeholder by placeholder. It is never part of the framed content, never serialized and never logged.
  The values are untrusted text; an app that reads them checks from which connection they come. Nothing to change in an app.

## Unreleased (one chat window)

- **UI:** a frame around several apps can draw the card and the head of the chat window once for all of them: new `<kc-outer-panel />` in
  `@cogiart/common/frame`. The apps are its content; `state` is what the app in front reports, `asked` goes to that app's `act`.
- **An app takes part by saying so:** `kcStartApp(root, config, { panelOutside: true })`. Its `kc-panel-frame` then draws neither card nor
  head in such a window and fills the place it is given; everywhere else it looks as before. The frame reads `KcFrameHandle.panelOutside`.
  Raising the version alone changes nothing, and `KC_FRAME_CONTRACT_VERSION` stays 1.
- **UI:** `kc-panel-frame` has the new inputs `actions` (the app's own commands as data, output `actionChosen`), `newLabel` (the app's
  word for the new-conversation command) and `fill` (the card takes the whole window but for a narrow edge, so a panel page needs no
  sizes of its own). Commands projected with `kcPanelActions` stay in the app's own head only: move them to `actions` before
  `panelOutside`. New symbol names `cancel`, `open` and `back`.
- **UI:** a panel that was hidden and is shown again stands at the end of what came meanwhile, unless the person had scrolled up or
  `follow` is false. A long name in the head is cut with an ellipsis instead of wrapping.

## Unreleased (reading tools without input)

- **MCP client:** once a run carries foreign content, an `Allowed` tool that only reads and takes no input at all runs without a
  question when it is called without arguments. Its schema has to say so: an object, no `properties`, `additionalProperties: false`. Every
  other call waits for the owner as before, and such a call marks the run like any other.

## Unreleased (connecting an app with scripts of its own)

- **Server scripts:** `<app>-connect <other app>` also takes an app that these scripts did not set up, when its
  `/etc/<other app>/frame.conf` names `SAME_SERVER_PATHS` and `SAME_MACHINE_SWITCH` ("Connections between apps" in
  `deploy/server/README.md`). Nothing changes for apps with a `server.conf`,
  except: when the other app issues no secret, or the run is interrupted before that, the switch the run turned on goes off again.
- **Server scripts:** going back to the release before also brings the database back on a server with bash older than 5.3 (Ubuntu 24.04);
  before, the app stayed stopped there, with the dump kept.

## Unreleased (Latin script for spoken German, English, French, Italian)

- **API:** a transcription for these languages no longer returns Cyrillic or Greek letters: the recognition model sometimes wrote a
  short word such as "Ja" in Cyrillic. A German answer of one word written in English ("Yeah.") becomes German ("Ja."). Nothing to
  change in an app.

## Unreleased (chat line without a bubble)

- **UI:** `kc-chat-line` has the new input `plain`: no bubble around the content, for content with its own surface such as a card.
  The symbol stays beside it, the time stands below it, on the end side. Lines without the input look as before.

## Unreleased (one chat line)

- **UI:** new `kc-chat-line` in `@cogiart/common/bar`, the shared look of one message: a person beside an own message, the app's role
  icon beside an answer, bubble, time and a place for actions below it. Inputs `appRole`, `roleLabel`, `own`, `time`, `timeIso`;
  content goes into the bubble, elements with `kcChatActions` below it. An app removes its own bubble styles when it takes it.
  It needs the global `.sr-only` class of `kc-global.scss`.

## Unreleased (signed out in the confirmation window)

- **UI:** with `KC_CONFIRM_SIGN_IN_PAGE` provided, the confirmation page goes to the app's sign-in page from the small window and the
  client window too, not only from the whole page, and comes back to the same confirmation (`back=1` marks the way back; signed out
  there, the page stays at its text).
- **An app that names the page** has to accept the way back as a return address after sign-in: `kcConfirmIsReturnAddress` from
  `@cogiart/common/confirm` says which addresses that are.

## Unreleased (menu of the apps)

- **UI:** the row of app symbols in the header is gone, in an app on its own address and in the frame around the apps. The logo at
  the top left carries a menu of all apps: a right click or the context key on the logo, or the arrow beside it, opens it.
  `kc-app-switcher` no longer exists (it was never exported); new text key `frame.apps-menu`.

## Unreleased (card widths)

- **UI:** a card on a settings or profile page is one column of the card grid or two (`container-setting-double`, from
  `kc-shared-looks.scss`, which sets the width only, so the look stays with `container-setting-small` or the card itself); the log
  of the model update is double. No card spans the whole width: replace a local
  `grid-column: 1 / -1` with the shared class. The card grid is now a CSS query container, so it takes its width from the page
  around it and never from its cards.

## Unreleased (profile picture in the shared navigation)

- **UI:** `KcFrameShell` has the optional field `profilePicture` and `<kc-outer-frame />` the input of the same name. A frame around
  several apps passes its own address there; without it the navigation keeps the user icon. An app that reports none stays valid.

## Unreleased (own page and the app's rules)

- **With `Hosting.FrameOrigins` set, `POST api/session/notices/seen` is done on the app's own page**: 403 with
  `X-Kc-Fresh-Sign-In: own-page` from anywhere else. `<kc-owner-notices />` already leads there. Reading stays open to the frame.
- `POST api/speech/models/install` and `DELETE api/app-link/source` answer with the app's own rules first and ask for the proof after them.

## Unreleased (passkeys: which routes, which address, notices)

- **A passkey confirms one change; lasting access is given with password and code:** `POST api/app-link/codes`, `POST api/app-link/source`,
  `PUT api/app-link/clients/{clientId}/sign-in`, `POST api/app-link/clients/{clientId}/shared-settings`, `POST api/mcp/tokens`,
  `POST api/devices/pairing-code`, `POST` and `PUT api/mcp-client/connections…` and `PUT api/mcp-client/tools/{toolId}/policy` take no passkey. The README names the routes that do.
- **In the server mode `Auth.PasskeyOrigin` has to be `Hosting.PublicOrigin`**; otherwise the app does not start.
- **New kinds of security notices: `PasskeyAdded` and `PasskeyRemoved`** with the name of the passkey. `<kc-owner-notices />` has their texts;
  an app with its own `IOwnerSecurityNotices` or page adds a text for both.
- **UI:** inside the frame around the apps `kcOwnProofInterceptor` asks nothing, the demand goes to the caller. Before a new password
  (`KC_OWN_PROOF_ACTIONS.passwordChange`) the dialog says that the passkeys stay.

## Unreleased (cards like the web app)

- Providers and models cards offer their search only above 8 entries; discovering providers is a magnifier.
- A provider row shows the address; where a provider is moved into the explanation "what goes to the providers" (only a provider on
  the own computer says so in the row too). The star sentence moved into the explanation of the models card.
- Selects and sliders in settings cards have a white field, a fine rim, a chevron and a quiet slider bar.
- **`[kcOpensElsewhere]`:** inside a frame the fields of the speech and linked apps cards are no longer disabled; they look as usual,
  are announced as read only and a press opens the own page.
- Dialogs keep head and foot in sight, only their body scrolls.
- `[kcOpensElsewhere]` is exported from `frame`.
- The task card of the AI section inside a frame leads to the own page with a head command; the note stands only without an
  address of the app.
- `provideKcConfirmWholePage` takes a second, optional argument for further small windows of an app.

## Unreleased (settings cards inside a frame)

- **`windowAt` on the providers, models and speech settings cards, the AI section and the linked apps card:** set it (the server the
  frame asks, e.g. `home`) when the page stands inside a frame around several apps. Protected steps of providers and "add model" then
  open the frame's small window (`KC_FRAME_OUTSIDE.confirm`), everything else that writes opens the own page. The server must serve the
  window's page `modal/<kind>` with **`kc-llm-window-step`** (kinds `KcLlmWindowSteps`). Without `windowAt` nothing changes.
- **Cards of the grid `page.card-grid` carry no inline margin any more**, so all are equally wide.
- Cards always show their title, also where the section above carries the same words; drop `::ng-deep` rules that hid it.
- `kc-app-sections` inside a frame draws no heading for the app: its sections stand on the same level as the shared ones,
  and the app's name is only the label of the region.

## Unreleased (folding sections of a settings page)

- **`kc-section-header` can fold by itself:** `<kc-section-header [heading] foldKey="app.section" controls="id" #fold="kcFold" />` and
  `<div id="id" [hidden]="!fold.open()">`. Sections start open, nothing is stored; `unfold()` before a jump. With a fold key the title is
  in capitals. Without one the header is as before.
- **`kc-page-title` with `[foldAll]="true"`** shows two commands that open and close every such section of the visible page, also of
  another bundle in the same document (`KC_FOLD_ALL_EVENT`, detail `{ open: boolean }`).

## Unreleased (one look for the chat window)

- **`kc-panel-frame` looks like the chat window of the listening app**: its own border and floating shadow, no role stripe, the role icon in
  the role colour, the name in the label style, icon commands. An app removes its own border and shadow around the frame.
- **New on `kc-panel-frame`:** the slot `kcPanelActions` for the app's own icon commands, and `newDisabled`, `showClose`, `showNotice`
  and `follow`. A held Escape no longer closes. The bin command now reads "New conversation" and turns red on hover.

## Unreleased (passkeys as own proof)

- **New: `Auth.PasskeyOrigin`** lets the owner confirm an action with a passkey in place of password and code, together with
  `Auth.OwnProofPerAction`. Off by default. It needs `CogiArtCommonAreas.Passkeys` and a migration of the app; nobody else gets a new table.
  Routes of the app take a passkey with `.AllowPasskeyProof()`. See the README, "Passkeys as own proof".
- **UI:** `KC_OWN_PROOF_WHOLE_PAGE` and `provideKcConfirmWholePage(signInPage)`: a small window leads to the whole page when the passkey does not work there;
  signed out, the whole page goes to the sign-in and comes back to the same confirmation.
- The header of an own proof may hold 6 KB instead of 1 KB.
- The sign-in with a recovery code and the owner reset remove every passkey; they have to be set up again. So does the first sign-in at the
  house. The sign-in with a recovery code ends every other session, deletes the waiting link codes of a source and always finds a place, and the sign-in card says so before; the code is
  used up in the same transaction (`IOwnerSessionRepository.AddAsync` takes the code;
  `IOwnerSecondFactorRepository.TryUseRecoveryCodeAsync` is gone).
- The library now depends on the package `Fido2` 4.3.3 (MIT). An app with a package allow-list adds it, and one with its own licence page
  adds what `THIRD-PARTY-NOTICES.txt` lists; the file is published with the app as `CogiArt.Common.THIRD-PARTY-NOTICES.txt`.

## Unreleased (fresh sign-in for cloud services)

- **With the Auth area the API asks for a fresh sign-in before** a cloud speech model is chosen (or speech is switched on again with one,
  or the AI correction with a model on the internet), before the first choice of an internet model for the correction of dictated texts,
  before `POST api/speech/settings/cloud-consent`, and before
  an own AI provider on the internet is switched on again: 403 with `X-Kc-Fresh-Sign-In: required`, as when a provider is added; with
  `Auth.OwnProofPerAction` the own proof. Switching off, removing and withdrawing need none. The library's settings cards show the step; a
  page of the app that calls these routes itself has to offer it. The speech and AI routes must be pinned to the Auth scheme, like the
  other owner routes. An app whose own `ISpeechCorrectionModelResolver` takes another task or the default model asks for the fresh sign-in
  on that choice itself.

## Unreleased (page that shows several apps)

- **New: `Hosting.FrameOrigins`**, the origins of a page that shows several apps together. They write with the app's cookies; signing in,
  entries of passwords and codes, everything that needs a fresh sign-in and what takes a stored key or token away for good (deleting an AI
  provider, a tool connection, an access token, a paired device, a linked app) are done on the app's own page: 403 with
  `X-Kc-Fresh-Sign-In: own-page` (`KcFreshSignIn.OwnPageValue`). For routes of the app: `RequireOwnPage()` or `KcOwnPage.IsElsewhere(http)`.
  Empty by default, then nothing changes. See the README, "Extra origins".
- **New: every writing route states its kind**, `[KcWrite(KcWriteKind.Ordinary)]` or `.WithWriteKind(...)` (`Ordinary`, `OwnPage`, `Program`);
  one without a kind takes nothing from the frame. The routes of the library state theirs. Before an app sets `FrameOrigins` it marks its
  own routes and adds the two guard tests of the README (`KcWriteKinds.Unclassified`, `KcPipelineSteps.In`).
- **New: `MapCogiArtCommonConfirm` with `IKcConfirmSource`**: one confirmation without a password at `/modal/confirm`, in a window of its own;
  the yes holds for exactly what was shown. Nothing changes for an app without a source. See the README.
- **New: `GET /api/common/frame`** answers `{"writeRules":1}` while `FrameOrigins` is set, so the frame knows the app applies these kinds.

## Unreleased (restriction of the app's own sessions)

- **An app with `AppLink.SignInOnlyEnabled` has to register an `IAppSessionRestriction`** before `AddCogiArtCommon`, or it does not start:
  `services.AddScoped<IAppSessionRestriction, ...>()`. It says whether the session of a request is unrestricted (`None`), opened on the recovery
  way (`Recovery`) or with an emergency link (`EmergencyLink`); `Unknown` counts as restricted. The library's owner routes
  answer a restricted session with 403 and `X-Kc-Restricted`; a change that sends content out anew answers 403 with `X-Kc-Fresh-Sign-In: not-from-here`.
  An app with sessions of its own that leaves `SignInOnlyEnabled` off registers it as well. Nothing changes for an app that uses the Auth area.

## Unreleased (every page in the house)

- **`kc-app-frame` with `sharedInHouse` reports every page**, one without a `symbol` with the general symbol (`notes`); such a page used to be
  missing from the navigation of the house. They count for the limit of 12 pages, and their ids follow the same rules: lower case letters,
  digits and hyphens, unique among pages and settings sections. A report that breaks one of these rules is not sent at all.

## Unreleased (reading aloud keeps signs)

- **Fixed: a list line lost its minus when a sentence was cut before the number** (`- Refund incl. VAT. 500 CHF`). `splitSentences` now keeps
  the sign (`-`, `*`, `>`) of a line and its first number in one piece, up to the length limit of a piece; such a line is spoken once it is complete.
- **Fixed: `[Contract](No.3)` counted as a link when read aloud, and `No.3` was left out.** Only an internet address
  (`http://`, `https://`, `www.`, `mailto:`, `tel:`) is left out now; everything else, `/kg/d`, `/notes/12`, `#chapter` or a file name, is
  spoken as written, and so is text behind the marks of a code fence that is more than a language.

## Unreleased (bar dock)

- **New in `@cogiart/common/bar`: `kc-bar-dock`, the floating frame for an app's input bar** (place, dragging, arrow keys and reset,
  folding to a round button, remembered per app on this device). Content comes in as templates (`*kcBarDockContent`,
  `*kcBarDockAbove`, `*kcBarDockOverlay`); it is never shown in a window of the desktop client, nor on `/bar` and `/panel`. A `kc-bar`
  inside it connects itself. Nothing changes for an app that does not use it, except two new keys of the preference store,
  `assistant-bar-offset` and `assistant-bar-collapsed`. An app with its own guard over these keys must know that the library now
  owns them.
- The dock follows its own size: a growing text never pushes the bar out of the main area, and with `[barSpace]="true"` the app frame
  leaves as much room below the page content as the dock is high. Without a dock `barSpace` keeps the room for one line, as before.

## Unreleased (Markdown keeps the content)

- **Fixed: `kc-markdown` / `parseKcMarkdown` changed the content of some texts.** Now only clear markers disappear, in doubt a line stays as
  written. Stars need a word boundary outside (`5*3*2`, `a**2`, `*.txt` and `**/bin/**` stay), `file[1](v2).txt` is no link, `>` stays,
  `+` is never a bullet, and an item of a `-` or `*` list with a digit or a currency sign anywhere shows its `-` or `*` as written in place
  of the bullet, since it may be a minus. Every numbered item shows
  its number as written. Items without text, surplus table cells, the text after a code fence and indentation stay visible. A delimiter
  row of a table needs a colon or three hyphens per cell.
- **The address of a link or image is shown as plain text behind its text**, `text (address)`; still nothing can be clicked or is loaded.
- **Reading aloud follows the same rules** (`TtsTextSanitizer`): stars in calculations and paths, the sign of a line with a number and a plus are
  no longer taken out. The address of a link and the line of a code fence are still not spoken.
- For an app that reads the blocks itself: new block kind `rule` (`---`, `***`; its item is the line), new fields `markers` (what each
  item shows in place of a bullet: its number, `-` or `*` as written; `start` is only the first number) and `language` (code block); a table row can have more cells than
  the header. Tests that expect the old display need an update.

## Unreleased (overview blocks)

- **New entry `@cogiart/common/overview`: the building blocks of an app's overview page**, so every app's start page looks the same:
  `kc-overview-head` (title of the page), `kc-overview-grid` (a row of small or wide cards), `kc-overview-tile` (heading that leads to its page, loading and error with retry),
  `kc-overview-figure` (symbol, big number, short text), `kc-overview-list` (rows that lead to their item) and `kc-day-bar-chart`
  (count per day). The app supplies the data, the addresses and the texts. Nothing changes for an app that does not use them.
- **The overview head has a reload command** (`reloadLabel`, `busy`, `(reload)`; round icon with the two arrows, beside the title). It shows only
  when the app names it. The small figure cards are also higher on wide screens (room for a ring gauge).
- A card heading (`headingQuery`) and a list row (`query`) can lead to an address with query parameters.

## Unreleased (settings and profile only in the house)

- **The row with "For all apps" and the sections of the app above an app's own pages is gone** (`kc-settings-outline`, inside the client). The
  way to the shared pages is the gear and the picture; the sections of the app are in the list of the house.
- **In a plain browser the gear and the picture lead to the house as well**, for an app that sets `sharedInHouse`, once its server named the
  house (`GET api/app-link/sign-in/apps`) and the session is a full one of the shared sign-in. Otherwise they lead to the app's own pages.
  The question about unsaved input comes first. A house that is out of reach is noticed only when the page is loaded again, up to a
  minute later. **The house needs a way to the own settings of every app** (`<origin>/settings`), or they can only be reached by their address.

## Unreleased (after R3)

- **New entry `@cogiart/common/markdown`: every app shows an assistant answer the same way.** `<kc-markdown [text]="answer" />` shows
  paragraphs, headings as bold lines, lists, bold, italic, inline code, code blocks and tables, while the answer streams in. Text goes
  into the page by interpolation only: no HTML, links or images. Styles come from the standard tokens; no translation keys. A table
  wider than its place scrolls on its own. The flex or grid boxes around it need `min-width: 0`. An app with a renderer of its own
  changes nothing.
- **The frame switches between the apps of the shared sign-in.** In a plain browser `kc-app-frame` shows, right after the logo, one sign
  per connected app, the own one marked and the house last; a click asks about unsaved input and opens the other app in the same tab, from
  the settings at its settings. The house always opens at its settings. An app passes in nothing new: name and role come from the inputs
  `logoLabel` (or `KC_APP_NAME`) and `role`. Nothing shows in the client shell, in a session that is restricted or not signed in at the
  house, and below two apps (the house does not count). Header, rail and footer keep their sizes.
  - **Linked app:** new route `GET api/app-link/sign-in/apps`, `AllowAnonymous` for the framework: it answers 401 without a session and
    403 to a restricted one. An app with route inventories (guard tests) adds it. Every full session of the
    app gets the list, also one the app opened at a door of its own (`ISignInAppSessions.CurrentSessionAsync`, which such an app
    implements; without it the list is empty). A page that reads the session itself calls `setKind`; the frame shows the signs while the
    kind is the shared sign-in.
  - An app that keeps work across its own pages, which its leave guard therefore does not ask about (a draft in a page that stays mounted),
    provides `KC_HELD_ON_APP_SWITCH`, a function that answers true while such work would be lost. Without it that work is lost unasked.
  - **Source:** new route `GET api/app-link/sections/apps`, link token only, asked for with the existing right `sign-in`
    by a link that would be in the list itself, else the answer is `NotGranted`. It names the *other*
    living links that have that right and a clean origin: name, role, origin, nothing else. An app that is a source adds
    the route to its inventory and may set `o.AppLink.AppRoles["<app name>"] = "listen" | "write" | "conduct" | "research"`; a role only
    picks the sign that is drawn. An app without a known role shows its first letter.
  - **Source, for its own pages:** new route `GET api/app-link/clients/apps`, kind `Read`, owner session, refused to a restricted one. It
    answers the same three values for every such link; the source itself is not in it. A source adds the route to its inventory.
  - Only https origins count. While the source itself runs on http on this computer (`AppLink.SourceAddress`, not in the server mode),
    `http` to this computer counts too. The answer is kept for 60 seconds. An older source, an error or a source
    out of reach means no signs and no message: update the source first, then the apps. No migration.
- **The page before the shared sign-in says when no password is needed** (`kc-house-sign-in`, new text `auth.house.already`): only if the
  owner is already signed in there.
- **A page that stays open loads a new version by itself.** `provideCogiArtCommon` does it; no app line is needed. When the page
  is shown or focused, and every five minutes while shown, it reads its index document past the cache and, when the main script
  has another name, loads the same address again, once per version. It waits while a text field or editable area was changed, a
  dialog is open, a recording or an answer runs, a request is pending or a report of unsaved input stands. A field of an Angular
  form counts only once the form calls it dirty; any other field filled by a binding counts as changed and makes the page wait.
  An app that holds something the page does not show says so with `KcPageHoldService.hold()`. A release that changes only styles
  or texts is not noticed.

- **The microphone follows a switch between the apps in the client.** `kc-bar` does it itself; an app that already hands it a
  `SpeechInputController` needs no code. In the bar page `/bar` of a client that announces `followsMicrophone` the bar reports
  whether the talk mode is on or off, and the bar switched to takes that state as a click would (the app's `microphonePressed`
  is emitted). Nothing happens without speech recognition or during a recording, and nothing is switched on while the bar is
  locked or awaits an answer. An older client changes nothing.
  - New: `SpeechInputController.follow()`, `KcShellBridgeService.followsMicrophone()`, `isBar()`, `reportMicrophone()`, the message
    `microphone`. A spec that stands in for the controller in a bar with such a client needs `follow`.

- **Server: an app can use the speech service another app brings to the server.** New key `SPEECH_APP=<app>` in `app.conf`; setup then adds
  `<app>-speech` (`--check`, `--remove`). It gives the app a client key of its own (`Speech__ApiKey`, `Speech__LocalSttUrl` in its settings
  file) and the service its hash; the first app restarts the service once. The service has to be 1.2.0 or later. An app without the key
  changes nothing. The service knows an app by its `APP` without underscores (`my_notes` is `mynotes` there); two apps of one server that
  come out alike are refused. An app that uses it has to start with an empty `Speech__LocalSttUrl`: `--remove` leaves it so. Not tried
  with a real speech service yet. See `deploy/server/README.md`, "The speech service of another app".

- **No speech model is downloaded without an explicit yes.** New switch `KcSpeechOptions.AutoInstallModels`, **default `false`**.
  - A server that relies on the automatic installation sets `o.Speech.AutoInstallModels = true`; without it a missing model is only
    listed and reported, and the owner loads it on the speech settings card. Installed models keep working unchanged.
  - New route `POST api/speech/models/install` `{ modelIds }` (kind `Write`, 202): only ids the status shows as missing; refused to a
    session opened with a recovery code; proven at the house while the owner signs in there; not mapped with `SettingsOnly`. An app
    with route inventories (guard tests) adds it.
  - `GET api/speech/status` may carry `missingModels`. New values `SpeechModelInstallState.NotInstalled` and
    `SpeechFailureKind.ModelsNotInstalled` (409). Texts that promised an automatic download changed.

- **One password after the first sign-in from the house.** While an app's own door is closed (`Auth.SignInAtHouse` or the marked row), its
  first unrestricted sign-in from the house removes the password hash, the authenticator and the recovery codes in this app and ends the
  sessions opened with them. Sessions from the house, access tokens, devices and connected apps stay. A pairing, an emergency link and a
  restricted session remove nothing. No migration, no setting.
  - `IOwnerSessionRepository.AddAsync` has a last optional parameter `ownSignInSeen`; only an app that implements the interface itself adds it.
  - Server: `<app>-join-house --replace-own-sign-in` joins an app whose owner has a password of its own, once the house has an account. When
    such a run fails before the app belongs to the house, it leaves no link that signs in and the app's own door opens again; an app root
    had linked before stays closed until root decides. `--way-back --ask-house` also says `house-link-held=yes|no`; the switch refuses a
    release that does not, and so does every run after one that was killed. Without the switch such an app is refused as before.
    `<app>-restore` says when the restored owner has a password of their own. Run setup again to get the scripts. While the sign-in at the
    house is set, `<app>-install-release` switches only to releases that list `way-back`.
  - An app whose privacy text names the password, the authenticator and the recovery codes says that they are in this app only as long as
    the owner does not sign in at the house.

- **Texts after the sign-in moved to the house.** Apps with a sign-in of their own keep every text; no route and no right changed.
  - The reason of a restricted session follows its kind (`KcSessionRestrictionService.setKind`, `kcSessionKind`): recovery code, recovery
    code at the house, or emergency link. `SessionStateService` sets it; an app that reads the session itself calls `setKind` with
    `kcSessionKindOf(state)`. An app with an error helper of its own returns `restrictedErrorKey()` instead of the constant
    `RECOVERY_RESTRICTED_ERROR_KEY`.
  - `ai-settings.model.empty` and `ai-settings.provider.empty` (app texts) get the parameter `card`, the present title of the card that
    takes settings over. An app that writes the title into them replaces it by `{{card}}`; `kcSourceCardTitleKey()` gives the key.
    The text about a resting speech provider names the card only while it is on screen, so it also holds in an app without the card.
  - The source card of an app that signs in at the house takes no code and says who connects it; the question before Disconnect says
    that nobody can sign in afterwards. `KC_APP_LINK_CODE_HINT_NAMES` no longer holds the title of that card, as it takes no code.
  - The authenticator card says below the new recovery codes that only this session stays signed in. An app without a name of the house
    uses `auth.house.going-generic` and `auth.house.not-linked-generic`.

- **First visit in plain words.** An app's specs that read the old texts have to follow. No route and no step changed.
  - Sign-in card: a fixed hint below the form about a lost phone or a forgotten password (`auth.sign-in.help`); a wrong answer
    names the password alone only where there is no second step (`auth.error.wrong-password`, also in the step-up form).
  - The warning about a lost phone stands at the QR code, before the code field, at the set-up of the authenticator app.
  - No text names an installer any more; the confirmation at the house says that it lasts 15 minutes and its buttons say what they do.
  - Connected apps: the hint of a new code says where it goes in the other app; a line explains the shared sign-in
    (`app-link.clients.sign-in-hint`).
  - AI: the warning about a missing model gives the steps in one order: provider, key, default model, each on a line of its own
    (`.readiness-reason`).
  - The advice of the notice about a new connection to the house warns first and reassures after.
  - The authenticator card shows no success notice at the set-up any more (`auth.totp.enabled-done` is removed): it could cover the
    recovery codes. It tells by `showsRecoveryCodes` whether they are on screen.
  - The switch to the recovery code has room at its sides; the page `/from-house` keeps off the screen edges.

- **Settings cards in words for people without technical knowledge**; what was shown before is folded under "Details". An app's specs
  that read the old places or texts have to follow:
  - Connected apps: permissions in words (unknown values as reported), counts of approved, new, changed, vanished and unusable tools;
    address, token, short name, versions and times are folded. The data-flow note and the limits sit inside
    "What connected apps can do here". The text `mcp-client.counts` is gone. New required app key `mcp-client.app.data-flow-short`:
    one short sentence about where the data goes, visible without unfolding.
  - Connected apps: the explanation of the switch for passing things on stands once above the list
    (`#kc-mcp-client-outside-hint`, every switch points to it); each row of the tool log names the app.
  - Speech: an app may add `settings.speech.cleanup.not-configured-details`, folded below "no smoothing service set up".
  - Tool log: tool names of known apps in the app's words; successful re-reads of the tool list are hidden behind a switch, refused and
    failed ones are always shown.
  - AI: a provider says where it is, its address is folded; the rows of the model update are folded, failed or switched-off models of
    the latest run stay visible; while no default model is chosen, tasks without a model are named and get the only ready model with one
    click.
  - Speech: an app can put `<kc-speech-outage />` at the top of its speech section; it then tells an outage once and the cards point to it.
  - `<kc-mcp-token-card>` emits `access` (active tokens, tokens of another scope than the default one, list not readable, unencrypted address) for a page
    that folds the card.

- **`<app>-owner` refuses what it does not know.** The command on the server hands on only the commands of the library and of the move of
  a sign-in, and only those the installed release lists in `RELEASE_COMMANDS`; `--reset-owner` and `--setup-link` need no word. Anything
  else, also no command at all, ends with exit code 2 and starts nothing; before, the app started as a second server. Apps: run setup
  again; an app with a command of its own adds it to the table in `deploy/server/owner-command.sh`. No migration.
- **Security notices are one short paragraph each** and name the time ("today, 02:55"). An app that provides `KC_OWNER_NOTICE_PLACES`
  (`linkSource`, `linkClients`: path, query parameters, fragment) gets a way button beside the notice, straight to the card that
  disconnects. A spec that reads the old heading or texts has to follow; the heading is now for screen readers only.
- **The tool list shows the app's own words for tools of known apps.** Provide `KC_MCP_TOOL_NAME_KEYS` (tool name to i18n key); the
  technical name stands small beside it. Every other tool keeps its own name in quotation marks. Title, further hints and input schema
  are folded under "Details". The tool list of the API carries the new field `knownApp`, decided like `onReadingList`.
- **The quiet hint about a voice that cannot speak** is given only to a person who works with speech in this session: used the
  microphone, switched spoken replies on, or had a voice that was ready. The next question removes it.
- **The card "Settings from another app" is titled "Shared sign-in and settings"** where the app signs in at the house.
- The texts of the notices "an app was connected" and "connected to the shared sign-in" tell it as something that happened, and on
  a phone the two buttons of a notice stand side by side.
- **The move of a sign-in says what changes.** `<app>-move-sign-in --check` names what is different after the move, and a finished move
  says where the owner signs in and, when the installed release of the app lists `emergency-link` in `RELEASE_COMMANDS`, how root makes
  a link for an emergency. An app that lists the word needs an `<app>-owner` that hands on `--emergency-link`; the one of these server
  scripts does. No migration.
- **In the server mode every command of the command line checks the key ring before it runs** (`--emergency-link` included) and does
  not run when the start would refuse the ring: exit code 1 and the way out (so `--way-back` on such a ring ends with 1, no longer 4; 4
  stays for an older database and, outside the server mode, for a ring that cannot be read). The one exception is `--emergency-link revoke-all`, which
  a rollback needs: it runs without the check and creates no key. An app with sessions of its own must end the session of an emergency
  link (`ISignInAppSessions.RevokeEmergencyAsync`) without Data Protection, or the command fails when a key would be needed. An app's own command can do the same with `KcCommandKeyRingCheck.RefusesAsync`; services it builds itself have to configure `CogiArtCommonOptions` (`Hosting.Mode`, `Hosting.KeyRingPath`), in the local mode too, else it refuses. See `README.md`,
  "A lost key ring certificate".
- **Security notices kept by the library (optional, off by default).** `options.OwnerNotices.Enabled`, `CogiArtCommonAreas.OwnerNotices`,
  `MapCogiArtCommonOwnerNotices` and `<kc-owner-notices />` keep the notices of `IOwnerSecurityNotices` in a table and show them until the
  owner has seen them, with texts for every kind in four languages. Only an app that switches it on needs a migration. An app with its own
  `IOwnerSecurityNotices` leaves it off and changes nothing; with both the start fails.
- **Choosing right after connecting an app.** After a tool connection was added, its tools open with the question what may be done. For an
  app that the program knows, one button allows the new tools on the program's own reading list (`KcMcpClientAppPartner.AllowedTools`);
  their names are shown before the click. An app counts as known when its server gives the partner's name and the connection was made by
  pairing or leads to this computer; every other connection is allowed tool by tool. A changed tool, a tool the owner has already set and
  every tool while another server answers stay out of the button. The tool list of the API carries the new field `onReadingList`. Apps:
  nothing to do; specs that add a connection must answer the tool request that follows. Each tool is looked at again before it is sent,
  also when the request is repeated after a fresh sign-in. No migration.
- **All tools count as new again** after the owner accepts a different server, or changes the address by hand: what was accepted and
  chosen before is forgotten (with a different server, the tool just accepted is the exception). Apps: nothing to do.
- **No question to the owner when the other app is not there.** Before a call is put to the owner because the tool is set to ask, a short
  check (3 seconds) asks whether the other app answers. If it is not reached or answers with a server error, the call ends as
  `Unreachable` and nothing waits; if it is only slow, the owner is asked. A call that waits because the conversation holds content from
  elsewhere and the connection can pass things on sends nothing before the owner's yes. Apps: tests of a call waiting for a tool set to ask
  need a reachable test server. No migration.
- **The input bar's speech message stands below the row** outside the client shell, so the field keeps its width on a narrow screen.
  Apps: nothing to do.
- **The speech texts name no product.** The language files of the speech area say "speech service" and, when it is down, that speech
  recognition or speech output is not running. Apps: check their own required speech texts for the same. No migration.
- **The return page of a house sign-in that is no longer valid offers to sign in again.** In a plain browser `from-house` has a
  button "Sign in again" beside the way back. While the app's session lives, the click starts a new proof at the house, and the
  waiting dialog is left with its button "Already confirmed"; without a session it starts the sign-in at the house and the owner
  lands on the page wanted before, also where the app is open under another host name than the one the house knows: the click then
  opens that page under the known name. Nothing starts without the click. Specs of an app that expect only the way back there need the
  button too. Nothing else to do for apps.
- **The release command guard asks for both sets of a house sign-in.** `KcReleaseCommandList.Problems` now reports an app that names
  `HOUSE_SIGN_IN_SETTING` in `app.conf`, calls `KcOwnerCommandLine` and does not list `way-back` or `emergency-link`. Without the
  latter `--rollback` ended no emergency link. Apps: add the word to `RELEASE_COMMANDS` and run setup again. No migration.
- **Wording of the sign-in and the proof at the house.** The dialog for a yes to another app says what it opens (15 minutes of sensitive
  changes) instead of "this one action only"; the sign-in card says that one click leads to the house; the card of a proof at the
  house has new words for its sentence and both buttons ("Sign in at ...", "Already confirmed"). Specs of an app that look for the old
  words need the new ones. Nothing else to do for apps.
- **The proof step says what happens after it.** Every card that sends a change by itself names it, drops the waiting change after
  five minutes and says that nothing was changed. While the model list is updated, the models card offers no other change, and the
  other way round. Nothing to do for apps.
- **An access that outlives the session is stored only while the session holds (security).** A request already under way could still store
  an access token, a tool connection or a link to a source after an owner reset or a sign-out everywhere. With the library's sessions
  `POST api/mcp/tokens`, `POST api/mcp-client/connections`, `PUT` of a connection's address or token and `POST api/app-link/source` now
  check the session and the credential number again in the transaction that stores: 401 when the session ended meanwhile, 409 with
  `code: "access-data-moved"` when only the number moved. A source whose code was used up by a refused link is told, as well as it can be.
  If the source does not confirm that, a warning with the id of the link is logged. Giving a connected app the sign-in right
  (`PUT api/app-link/clients/{id}/sign-in`) follows the same check and answers. The card of the tool connections has its own text for that
  code. With the Auth area on, `MapCogiArtCommonMcp` and `MapCogiArtCommonAppLinkLinked` with another scheme than `Auth.SchemeName` now
  log a warning at start, as the source already does.
  Signing out keeps what is already stored, as before. **An app with sessions of its own has to close this window itself**, and an app
  that implements `IMcpTokenRepository` or `IMcpClientRepository` itself has to join the open transaction of its database context when it
  adds a row. No migration.
- **An app with sessions of its own learns that the access at the house changed.** The house names the number of the owner's credentials
  (`OwnerAccount.CredentialVersion`) in its sealed status answer, to an app that asks for it, also with "ended" and "revoked". Another
  number than the last one of this link ends the derived sessions of the app, never an own one, and voids the sign-ins begun before it;
  the first number of a link ends nothing.
  With `ISignInAppSessions.ReportsHouseChanges` (new, default false; needs `IOwnerSecurityNotices`, else the start fails) the app also asks
  in the background, at the start and every five minutes, without naming a session, and its owner is told: `HouseCredentialsChanged`
  (password, authenticator or recovery codes changed, or signed out everywhere; it is not known which: name all four),
  at most once an hour, further changes make one notice after it; `HouseLinkEnded` (6: the connection was ended at the house, not in the
  app); `HouseUnreachable` (no answer for about an hour); `HouseCredentialsNotNamed` (7: the house answers but no longer names the number
  it named before; no session ends) and `HouseReachableAgain`. An app that shows notices needs a text for each kind. A notice counts as taken when `NoticeAsync` returned;
  after a failure or 5 seconds it comes again with the next question and the same id. An older house names no number and an older app does
  not ask for it: nothing changes for them. **Apps with `AppLink.SignInOnlyEnabled`: add a migration** (13 nullable columns in
  `app_sign_in_own_sign_out`: `credential_version`, `change_notice_id`, `change_notice_utc`, `change_house_name`, `change_tried_utc`,
  `ended_notice_id`, `ended_notice_utc`, `ended_house_name`, `silent_utc`, `silent_kind`, `silent_house_name`, `silent_notice_id`,
  `back_notice_id`). No migration for the others. A source with sessions of its own can name a number with
  `ISignInSourceSessions.CredentialVersionAsync`. Breaking for an app that implements `ISignInLinkedSessions`,
  `ISignInLinkedRepository` or `ISignInOwnSignOutRepository` itself (new members).
- **Security notices: several moved AI addresses share one time limit.** They are handed over one after the other within 5 seconds in
  all, so a slow app does not hold up a disconnection. `OwnerSecurityNotifier.TellAsync` returns whether the app took the notice.
- **AppLink source: a waiting link code ends with the sign-in it came from (behaviour change).** Every step that raises
  `OwnerAccount.CredentialVersion` (signing out everywhere, ending the other sessions, a new password, setting up or removing the
  authenticator, new recovery codes) now deletes all waiting link codes in the same transaction, also one offered by root with
  `--pair-offer`: offer again after such a step. Ending one session (signing out, a sign-off
  from a linked app) deletes them too, without raising the number; a sign-in that replaces or pushes out a session leaves them. A sign-out never fails
  over it: if the lock is not free within three seconds the session has ended all the same, a warning is logged and the code runs out by
  itself (10 minutes at most). Connected apps stay. A source with the Auth area on that maps its link routes with another scheme than
  `Auth.SchemeName` now logs a warning at start. With the library's sessions `POST api/app-link/codes` stores the code only while the session is active and the number unchanged: 401 when the session ended meanwhile, 409 with `code: "access-data-moved"` in the
  problem details when only the number moved; the card has its own text for that code, also when an app sends it from its own route. **An app with sessions of its own has to do both itself**, see the documentation of `AppLinkSourceService.CreateCodeAsync`.
  No migration.
- **Auth: setting up the authenticator answers 409 when only the credential number moved.** While the session is still active
  `POST api/session/totp` answered 401 then, which reads as a wrong password; it is an empty 409 now, as with the other steps. An ended
  session stays 401, a wrong code 422. The authenticator card closes the started set-up then and keeps the message. Nothing to do in an app.
- **The AI cards ask for the proof at the house.** Default model, model of a task, switching and deleting a model, deleting a
  provider and the model update show the step when the server asks for it and then send the same change once; no question is asked
  twice, and Cancel changes nothing. The return page waits three seconds (before: one) for the tab that asked. Nothing to do for apps.
- **House page: nothing is shown after the answer.** After `KcHouseWayService.leave` with a final answer `shown()` is null; a page that
  says something afterwards keeps that text itself. A secret kept for a repeat after a proof is dropped after five minutes, and a
  missing proof no longer hides the button to allow.
- **`deploy/server`: `<app>-join-house` hands an app's sign-in to the house in one command.** Setup installs it where `app.conf` names
  `HOUSE_APP` and `HOUSE_SIGN_IN_SETTING`; the release has to list `pairing way-back`. An app needs to bind `Auth.SignInAtHouse` to a setting (off by default) and
  name it there. `--way-back` without `--confirm` now also prints `owner=`, `house-link=` and `app-name=`, with `--ask-house` also
  `house-answer=`; `--reset-owner` without `--confirm` prints `owner=`. `IOwnerReset` has the new member `OwnerOriginAsync`. A change of
  `way-back.sh` alone is now noticed by `install-release`. No migration. See `deploy/server/README.md`, "Pairing with the house".
- **McpClient: a partner's reading tools can run without asking.** `KcMcpClientAppPartner.AllowedTools` (optional, a part of `Tools`) is set to
  "allowed" at the first pairing, and only for tools that say they only read. An app that uses it has to say so in its question
  (`CONNECT_QUESTION_<app>`), with what still asks and where the read text goes. Connections that exist stay as they are. No migration.
- **`RELEASE_COMMANDS` knows `owner-handover`.** For the releases of the house and of the app whose owner's sign-in moves to the house.
  The app builds these commands itself; `KcReleaseCommandList` accepts the word unverified. Nothing to do for other apps.
- **Sign-in log: kind `SignInTakenOver` (10007)** with its text in the four languages, for the app that takes over the owner's
  sign-in from another app. Nothing to do for other apps.
- **`RELEASE_COMMANDS` knows `owner-handover` and `owner-mark`.** For the releases of the house and of the app whose owner's sign-in
  moves to the house: the first says it can move, the second that it knows the mark of a moved sign-in. The app builds this itself;
  `KcReleaseCommandList` accepts both words unverified. Nothing to do for other apps.
- **No sign-in is offered that cannot work.** In the local mode `api/app-link/sign-in/source` names no source that is on another computer.
- **`deploy/server`: `DB_EXTENSIONS` in app.conf.** Setup creates the PostgreSQL extensions an app needs and may not create itself (a fixed
  list, today `vector`) in its database, and backup, restore and the way back of an upgrade carry them. The app must not create or update
  them in a migration. Apps without the key need no change. See `deploy/server/README.md`, "Extensions".
- **The proof at the house, pages.** `kc-step-up-form` shows `kc-house-proof` where the owner signs in at the house; an app with a
  dialog of its own uses that component. A house page shows no button to allow while `KcHouseWayService.mayAllow()` is false. The
  client shell's requests for a proof are no longer approved by `KcSignInAnswerService` but handed to the page at `/allow`, which
  the house therefore needs. The speech card, the default question of the shared settings card and the switches of a tool connection
  show the step when the answer asks for it and then send the same change again, as do the access tokens, the pairing code and
  the other writes of the tool connections (`kc-step-up-again`). New texts `auth.house.proof.*`, `auth.house.no-proof`, `auth.error.house-unreachable`.
- **Security notices to the owner.** An app that registers `IOwnerSecurityNotices` is told when an app connected to it, when root connected
  it with a source, and when the source moved an AI service to another address: an id, the kind, the name and the time. At first only these three
  events; the ones of the house are named above. The name can come from the app that connects and may be an address: show it in quotation marks and
  never as a link. The library calls it once the change is stored, in a scope of its own; a failure, or an app that takes longer than 5
  seconds, is logged and changes nothing. Without an
  implementation nothing is told: the sign-in log names a connected app and a moved address as before, but not the connection root made. No migration in the library; the app keeps its open notices.
- **Apps with the library's sessions take the owner's proof from the house.** While the owner signs in at the house, `sign-in/fresh/start` and
  finish make the asking session fresh for 15 minutes, and the steps that need a fresh sign-in open with it: AI providers, the link to
  the source including its removal, access tokens, tool connections, pairing a device. Before such a step the app asks the house about the session at
  that moment; without an answer the step is refused with `X-Kc-Fresh-Sign-In: house-unreachable`, and a session without a proof now gets
  `required` instead of `not-from-here`. Password, authenticator, recovery codes and the local step-up stay `not-from-here`, and so do a
  restricted session, one of an emergency link and an app with `Auth.OwnProofPerAction`. `MapCogiArtCommonSignInLinked` maps
  the start; nothing to add in an app, no migration. `RefusedAtHouse()` now closes a route also with a proof; for an own sensitive route
  that a proof at the house may open there is `ProvenAtHouse()`. New start reason `no-proof` (409): the house lets the app sign in, but
  gives no proof. An app with sessions of its own can ask with `SignInSessionKeeper.AskNowAsync`.
- **Letting content out anew needs the proof while the owner signs in at the house (behaviour change there, none elsewhere).** Agreeing
  to a cloud speech service, choosing a cloud speech model or switching speech on again with one, taking over the default model of the
  source and switching on an own internet AI provider, a tool connection that reaches outside or the AI correction of speech with an
  internet model answer `X-Kc-Fresh-Sign-In: required` without it. The same holds for every change of the AI settings after which, for
  the default model or a declared task, a model on the internet answers where a local one or none did, or one of the house where an own one
  did: choosing a model, and also switching off or deleting a local model or provider when an internet model steps in for it. The model
  update asks when it could bring that about. Declining, withdrawing, going back to a local model, another own internet model in place of
  an own one, and switching off or deleting where nothing on the internet steps in stay free. `SpeechSettingsService.UpdateAsync` takes
  `proven` and answers `ProofNeeded`; `SendsOutAnewAsync` is gone. Changes of the speech settings wait for each other. The UI starts the proof as for the
  other steps. The house is asked only after a JSON body has arrived completely; one over 1 MB is refused with 413 on such a route. A
  sign-in more than 60 seconds ahead of the clock is not fresh. `Auth.SignInAtHouse` together with `Auth.OwnProofPerAction` stops the
  start.
- **Auth: a credential version of the owner row.** `OwnerAccount.CredentialVersion` starts at a random number per row and is raised by a new
  password, setting up or removing the authenticator, new recovery codes and signing out everywhere. A sign-in opens a session
  only while the number it was checked against is stored, and a change of the password, the authenticator or the recovery codes also needs the session that makes
  it to be active. Apps with the Auth area: add a migration (column `credential_version` in `owner_account`; existing rows get their
  random start from its default). Breaking for apps that implement or call them: `IOwnerSessionRepository.AddAsync`,
  `IOwnerAccountRepository.SavePasswordAsync`, `IOwnerSecondFactorRepository.EnableTotpAsync`, `DisableTotpAsync` and
  `ReplaceRecoveryCodesAsync`, and `OwnerSessionIssuer.OpenAsync` take the number instead of the password hash.
- **AppLink: an empty list of the source deletes nothing (behaviour change).** Until a linked app has taken over an AI provider
  of the source over the current connection, it keeps the providers it copied earlier, with their keys and its default model; one it
  refuses or that waits for the owner's consent does not count. `--link-to-house` and the source card say so in the four languages.
  From the first one taken over on the app follows the source completely, including deletions. A disconnection made at the source
  deletes the copied keys only in that case as well; else the copies stay as own providers. No migration; `AppLinkNotes` has the new
  members `KeptUntilShared` and `TookOverProvider`, and a revoked link can carry notes.
- **AppLink: `--link-to-house` replaces no own provider (behaviour change).** A provider of the house the app already holds as its own
  waits for the owner's consent on the source card, as with the automatic check; the own entry with its key stays in use. The command
  succeeds, takes over all other providers and names the waiting ones in the four languages. "Use these" on the web page is unchanged.
  A switched-off provider that needs no key and holds none does not count as an own one and is replaced.
- **AppLink: an own default model is not replaced without asking (behaviour change).** So far only a local one was asked about; now
  also one at an own provider on the internet, and one a local model of the source would replace, with a pairing by root and with every
  automatic check. The question and its button have new texts (`app-link.source.default-question`, `default-keep`), and
  `--link-to-house` names an open question. "Use these" is unchanged. This also holds while that provider is switched off but holds a
  key: the default then does not work, and no other model stands in, until the owner answers. An open question stays open when the
  provider is switched off or loses its key, because a choice once noted counts for as long as the connection lasts. Else a default at a provider that needs a key and has none is no choice and follows at once.
  `app-link.source.default-question-off` has a new text.
- **Hosting: the command `--check-key-ring` comes from the library.** `KcKeyRingCheckCommandLine` answers `yes` (exit 0), `no` (1),
  `empty` (2), `lost` (3) or `unknown` (4) and writes nothing; without a key in the ring it asks the database whether it holds protected
  data (`KcProtectedDataCheck`), and with readable keys it opens the secrets stored under the purposes in `check.Common`, so apply the
  settings of every area with a `SecretPurpose` there. An app calls it first in its `Program.cs` and only then lists `key-ring-check` in `RELEASE_COMMANDS`;
  `KcReleaseCommandList` now reports the word without this call and the call without the word (also for an app with a check command of its
  own). New guard helper `KcProtectedNameGuard`: every column for a `Protect` result has `Protected` in its name. No migration. See README,
  section 10.
- **AppLink: pairing by root.** `KcPairingCommandLine` (`--pair-offer`, `--link-to-house`, `--disconnect-all-apps`,
  `--forget-same-server`); an app adds it next to its other commands. Apps with the source side: add a migration (`pairing_app_name`,
  nullable; `return_origin`, nullable; `paired_by_root`, default false, in `app_link_client`). New setting `AppLink.ReturnOrigin`
  (in the server mode the public origin stands in); a pairing needs it. Breaking for an app that implements
  `IAppLinkClientRepository` itself: `RevokeAllAsync` is new (and for `IAppLinkLinkedStore`: `KnowsAttestationAsync`). A pairing ends
  the earlier links of the same app name. The app sends its return origin with the exchange and the house refuses another one (409);
  in the server mode a return origin is https. `--forget-same-server` also ends the emergency links and their sessions.
  `app_link_source.link_id` is now a concurrency token (no migration).
- **Pairing from an installer on a PC.** New program `cogiart-pair` (`tools/CogiArt.Common.PairTool`): it runs `--pair-offer` and
  `--link-to-house` itself, hands the code over in memory and takes the offer back when the app does not get paired. New command at the house
  `--withdraw-pairing <id>`, part of `KcPairingCommandLine`; `--pair-offer` writes one more line, which the app skips. An app that filters
  the switches before it calls `KcPairingCommandLine` adds the new one. No migration. See the README, "Pairing with the house".
- **Linked apps: emergency link.** `--emergency-link` (in `KcOwnerCommandLine`, nothing to add) opens an app whose owner signs in at the
  house once, for four hours and restricted, when the house does not let the owner in; `--emergency-link revoke-all` ends links and
  session. Apps with the linked side of the shared sign-in and the library's sessions: add a migration (table `emergency_link`). The table is
  used at every sign-in and after a "signed out everywhere" of the house, also when no link was ever made: raise the version and add
  the migration together. Optional
  setting `AppLink.EmergencyLinkFile` (local mode). New `OwnerAuthMethod.EmergencyLink` (5), log kinds 10005 and 10006, and
  `signedInVia` can be `EmergencyLink`. `EndOpenedUntilAsync` opens a transaction of its own. An app that lets a restricted session use a route of its own keeps the session of an emergency link out with
  `AllowRecoveryRestrictedSessionExceptEmergencyLink()`. See the README, "Emergency link".
  The page at `from-house` takes the link from there: it says what the link gives and uses it only after a click.
- **Apps with sessions of their own: emergency link.** Add a migration (table `emergency_link`, now part of
  `CogiArtCommonAreas.SignInOnly`). The table is read on every request, also without `AcceptsEmergencyLink`: raise the version and add
  the migration together. Nothing else changes until the app's `ISignInAppSessions` says `AcceptsEmergencyLink`; all new members
  have defaults, and the harness of the contract asks more of an app that holds such a session. No app says so before its page `/from-house` knows
  `#once=`. `MapCogiArtCommonSignInOnly` also maps the routes of the
  emergency link, so an app that lists its routes adds them. In code: `ISignInLinkedSessions.EmergencyHoldsAsync` is new,
  `IEmergencyLinkRepository.UseAsync` moved to `IEmergencyLinkAccountRepository`.
- **AppLink sign-in: the way through the browser, server part (breaking).** `approve` takes `{request, way: "browser"}` or
  `{request, askingOrigin}`, exactly one of the two; `askingOrigin` must equal the return origin stored with the link. Otherwise
  `refused`, now with a `reason` (`update-shell`, `no-return-origin`, `wrong-app`, `not-allowed`). Links made before the pairing have no
  return origin and get no yes until the app is paired. `approve` also answers `returnAddress` and, for an emergency sign-in,
  `restricted`. `start` answers `housePage` and the new reason `link-ended` (before: `not-linked`); a 409 of `finish` carries a
  `reason` (`unreachable`, `link-ended`, `start-again`) and after `unreachable` the same finish can be sent again; `source` also
  answers `returnOrigin`. The attempt cookie is named `kc_signin_<link id>_<attempt id>`; attempts open during the update start again.
  `finish` checks the link also when a session exists. **Raise server and pages together:** an older page sends no asking side. In
  code: `SignInStartRefusal` is now `SignInRefusal`; `SignInSourceService.ApproveAsync` and `SignInLinkedService.FinishAsync` have new
  signatures. No migration of its own. The attempt id is one text everywhere, 32 hex digits as in the request (`start` wrote it with
  hyphens before); `finish` takes both forms and answers any other `start-again`, not 400.
- **Several apps on one PC.** New settings `LocalApp` (default off, no migration): a state file per app that says whether it has a password,
  `--setup-link --to-file` (a page that leads to the setup link, only its path is printed) and, for the app that keeps the password of all,
  `KnownApps`. An app that sets `LocalApp.SetupLinkFile` can no longer read the output of `--setup-link` in a script: use `--to-file`. Unknown
  arguments after `--setup-link` now get the usage (2). See the README, "Several apps on one PC".
- **AppLink sign-in: the owner's proof at the house, server part.** A linked app that keeps its own sessions can have a sensitive change
  confirmed at the house, with password and code every time, for the one session that asked.
  **House:** `AppLink.FreshProofEnabled = true` (off by default; needs `Auth.OwnProofPerAction`, else the app does not start) and
  `app.MapCogiArtCommonSignInFresh(scheme, configure)` for `approve-fresh` and `refuse`. `approve` answers a proof with `ask` and the
  app's name, `paused` after two refusals, or `refused`, never with a release. A page that shows the question needs the matching UI.
  **App with `SignInOnlyEnabled`:** new route `api/app-link/sign-in/fresh/start`; implement `ISignInAppSessions.CurrentSessionAsync`
  and `ConfirmAtSourceAsync` (both have defaults; without them the route answers 401) and set `TakesProofOfHouse`, `RequestWithAsync` and
  `IsConfirmedByPasskeyAsync` in the harness of `SignInAppSessionsContract`. `finish` answers 200 `{"kind":"fresh"}` for a proof. Not
  offered to apps with the library's own sessions. In code: `SignInLinkedService.FinishAsync` returns `SignInFinishOutcome`,
  `ISignInApprovalRepository.CollectAsync` takes an end. No migration.
- **Sign-in log: a changed AI address** is recorded in a linked app (kind 10004). The owner is told of a pairing by root and of a
  changed address when the app registers `IOwnerSecurityNotices`.
- **AppLink: the server mode calls its source by https only (breaking).** Also a source on the same machine; a stored http address
  does not connect. A link root attested is called only while the source's host name leads to this machine.
- **AppLink: calls that stay on this server dial it.** In the server mode the exchange of root's pairing and every call of an attested
  link use their own client (`AppLinkHttpClientNames.SourceOfThisServer`): the name is looked up once, every address has to be a
  loopback one and exactly those are dialled. A test host that replaces the primary handler of the source client replaces this one too.
- **AppLink: pairing and sign-in stay on this computer in every mode.** Also on a PC, root's pairing and every sealed sign-in call
  dial this machine only, so a link to another computer shares settings and is never a source of the sign-in. `--link-to-house` on a
  database with pending migrations exits with 4, and the house's code stays open.

**When raising an app, per area** (details below). One migration of the app takes all new columns and tables; it is needed also without
partners.

| Area | What to do |
| --- | --- |
| Mcp | Migration: six columns in `mcp_access_token`, table `mcp_app_token_event`. `TokenLifetimeDays` at most 365. **With `AppPartners` in the server mode set `ServerAccess` to `Closed` or `ThisMachine`, else the app does not start; declare the partners in both cases.** |
| McpClient | Migration: `token_expires_utc`, `remote_token_id`, `setup_token_set_utc`, `setup_base_url`, `token_renewed_utc`, `token_renewal_failed_utc` and three `previous_…` columns in `mcp_client_connection` (all nullable), table `mcp_client_app_refusal`. **With `AppPartners` in the server mode set `HttpsHostsOnThisMachine = true`, else the app does not start.** |
| Sign-in | Migration: `owner_account.sign_in_at_house` (Auth area), `app_sign_in_approval.restricted` (sign-in source), `app_link_source.same_server_link_id` and table `emergency_link` (linked app; **with the raise, not later**: it is read at every sign-in, in an app with sessions of its own on every request). |
| AppLink pairing | Migration: `app_link_client.pairing_app_name`, `return_origin` (nullable), `paired_by_root` (default false). Set `AppLink.ReturnOrigin`, add `KcPairingCommandLine`. |
| Devices | `MaxLifetimeDays` is 1 to 365, no longer null. |

- **Emergency links end before a rollback.** `<app>-install-release --rollback` runs `--emergency-link revoke-all` with the newer
  release first; an app that signs in at a house lists `emergency-link` in `RELEASE_COMMANDS`.
- **The way back from the house.** New switch `--way-back [--confirm]` of the owner command line (`IOwnerReset` got three members) and
  `<app>-way-back` on a server; an app lists `way-back` in `RELEASE_COMMANDS` and names `HOUSE_SIGN_IN_SETTING` in `app.conf`.
- **Server setup: pairing and restore.** New keys `IS_HOUSE` and `HOUSE_APP` in `app.conf`: setup lists the house's host for a paired
  app, and `<app>-restore` ends the pairings before the app starts, only with a release whose own `deploy/app.conf` has
  `pairing` to `RELEASE_COMMANDS`. **The same now holds for ending the access between apps: an app with `--app-token` or `--app-connection` adds
  `connections` to the same entry**, else a restore no longer ends the access by itself and root is told how. See
  `deploy/server/README.md`. A pairing command of a side the app does not have now ends with exit code 9 (before 1), which the
  restore does not count as a failure.
  An app guards the entry with a test on `KcReleaseCommandList.Problems`.
- **Sign-in at the house in a plain browser, the app's side.** The sign-in card shows a button that leads to the house (in the client
  shell without the sign-in relay: the text to update the client). **An app that signs in at the house adds the route `from-house` with
  `KcHouseReturnComponent` (`src/house-return`)**, without a guard or resolver and exempt from any move of signed-out pages to the
  sign-in. It needs the server routes of the same way; take it only together with them.
- **Server setup: connections between apps of one server.** New keys `CONNECTS_TO`, `CONNECT_QUESTION_<app>`,
  `SAME_MACHINE_HOSTS_SETTING` and `SAME_MACHINE_SWITCH` in `app.conf`, the command `<app>-connect <other app>`, a daily timer
  `<app>-connections.timer` that renews secrets, and `<app>-restore` ends the connections of the restored app. See `deploy/server/README.md`, "Connections between apps". Apps without `CONNECTS_TO` need no
  change.
- **Frame: no jump to a section in the chat panel (behaviour change).** On `/panel`, a shell `open` for settings or profile is
  passed over, so the conversation stays. A jump to one entry is unchanged. Nothing to change in an app.
- **Mcp: a token lives at most 365 days (breaking).** `Mcp.TokenLifetimeDays` takes 1 to 365, anything else stops the start; the
  default stays 90. Tokens that exist keep their expiry.
- **Devices: a pairing always ends (breaking).** `Devices.MaxLifetimeDays` is an `int` from 1 to 365; null (no limit) is gone and a
  larger number stops the start. The default stays 365. The limit counts from the pairing, so a device paired longer ago than that
  pairs again.
- **Mcp: a job gives out its result only while its token is active (behaviour change).** Token and owner are read again when the work
  ended; a revocation written by another process, an expiry or a disabled owner meanwhile makes the job `Cancelled` without a result.
  The app still calls `IsTokenActiveAsync` right before it persists anything.
- **Mcp: the secret of a token issued for another app can be renewed in its row.** Apps with the Mcp area: add a migration (nullable
  columns `issued_for`, `renewed_utc`, `renewal_hash`, `renewal_suffix`, `renewal_expires_utc`, `renewal_set_utc` in
  `mcp_access_token`, unique indexes on `issued_for` and `renewal_hash`). `McpTokenSummary` has two more optional parameters. Breaking
  for an app that implements `IMcpTokenRepository` itself: `OfferRenewalAsync` and `TakeOverRenewalAsync` are new,
  `FindActiveByHashAsync` also finds a renewed secret that waits, a revocation drops that secret, and the cleanup spares rows with
  `issued_for`.
- **Mcp: commands that issue, renew and deny a token for another app.** `KcAppTokenCommandLine` (`--app-token …`) for the apps of the new
  option `Mcp.AppPartners`; without partners no command does anything, but the migration is needed all the same. The owner reset now keeps a row issued for another app and revokes it.
  Breaking for an app that implements `IMcpTokenRepository` itself: `FindIssuedForAsync`, `IssueForAppAsync`,
  `DenyAppAsync`, `KnowsAppTokensAsync` and `RevokeAllIssuedAsync` are new. The migration also needs the table `mcp_app_token_event`, one row for each step of a
  command. `--app-token revoke-all` is for after a restore. "A new yes is needed" is exit code 7 with both commands, "run it again after the first
  start" is 8.
- **McpClient card: the end of a token.** The connections card shows until when a token is valid ("not known" without a date) and the last
  automatic renewal, warns from 14 days before the end and when renewing fails, and says what to do once it has expired. The list carries
  `tokenRenewedUtc`, `tokenRenewalFailedUtc` and `madeBySetup`; `McpClientConnection` (UI) has these and `tokenExpiresUtc` as required
  fields, so typed test data of an app needs them. `InvalidTokenExpiry` is answered under the field `TokenExpiresUtc`.
- **McpClient: a setup can connect the app to another app.** `KcMcpClientOptions.AppPartners` with the other app's server name and the
  fixed tool list and `KcAppConnectionCommandLine` (`--app-connection pair|tools|due|renew|status|changes|accept|separate|separate-all`), the receiving end of
  `--app-token issue|renew`. Partners in the server mode need `HttpsHostsOnThisMachine`, on the issuing side `ServerAccess` `Closed` or `ThisMachine`,
  else the start stops. `StaysInside` on a partner starts its connection with "can pass things on" off. Apps: the migration also needs the table `mcp_client_app_refusal` (key `owner_id`, `app`): the owner's no after a
  deleted connection, an owner reset or a restore. An app that implements `IMcpClientRepository` itself: `DeleteAsync` takes the no,
  `KnowsSetupConnectionsAsync`, `FindRefusalAsync`, `AddRefusal` and `RemoveRefusal` are new. New audit kind `ConnectionSeparated`.
- **Going back to an older version after apps were connected:** go back only to a version that has these columns and tables. An older one
  does not know the owner's no: undoing the migration deletes it, and the old cleanup removes revoked tokens after `TokenRetentionDays`.
  If an app has to go back further, run `--app-token deny <app>` for every app the owner said no to once the newer version is back,
  and on the receiving side `--app-connection separate-all`.
- **McpClient: the secret of a connection a setup made can be renewed.** `McpClientTokenRenewalService`; apps add a migration (nullable
  columns `remote_token_id`, `token_renewed_utc`, `token_renewal_failed_utc`, `previous_token_protected`, `previous_display_suffix`, `previous_token_expires_utc` in
  `mcp_client_connection`). The nullable columns `setup_token_set_utc` and `setup_base_url` belong to the same migration. New audit kind `TokenRenewed`. An app that implements `IMcpClientRepository` itself: `ProtectedTokensAsync`
  also returns `previous_token_protected`.
- **McpClient: a connection knows when its token expires.** Apps: add a migration (nullable column
  `mcp_client_connection.token_expires_utc`). `AddAsync`, `ReplaceTokenAsync` and `ChangeEndpointAsync` take an optional
  `tokenExpiresUtc` (UTC, not past, otherwise the new outcome `InvalidTokenExpiry`); without it the moment is not known. The list
  carries `tokenExpiresUtc`. Breaking for apps that build `McpClientConnectionSummary` themselves: one more required parameter.
- **Frame: a jump to one entry from the chat panel.** On the page `/panel`, `KcItemJumpService.offered()` now asks for the marker
  property `openItemFromPanel` (`openItem` alone offers nothing there, so a panel with an older client shows no jump). To offer
  one, the panel renders its command only when `offered()` and calls `jump(role, item)`, as in the main window.
  With `kc-panel-frame` there is nothing else to wire: the frame shows a failed jump. A panel without that frame shows
  `KcShellNoticeService.text` itself (an i18n key, `role="alert"`) and sets it to null when the person dismisses it; the library
  empties it at the next jump and when the page is hidden.
- **A restricted session is refused what needs more, also without any setting (behaviour change).** An app session opened through a
  restricted yes (the owner signed in at the source with an emergency code) answers every route with a fresh sign-in or
  `RefusedAtHouse` with 403 `X-Kc-Fresh-Sign-In: not-from-here`. The way out: sign in normally at the source, then open the app
  again. A source says yes to such a session only while there was no normal sign-in since it began (`SignInSourceSession.StartedUtc`;
  an own `ISignInSourceSessions` without it gives a restricted session no sign-in).
- **An app with a sign-in form of its own reads `signInAtHouse` itself** from the session state and shows no password field then.
- **`Auth.SignInAtHouse` without the Auth area stops the start** (it closed nothing there; an app with its own accounts does not use
  it). The owner reset keeps an owner of the house: an empty marked row takes the old one's place, no setup opens.
- **A restricted sign-in reaches apps that can hold it (a migration for every sign-in source).** `app_sign_in_approval` has the new
  column `restricted`, and an app with sessions of its own on the source side answers
  `ISignInSourceSessions.SignedInNormallySinceAsync` (the default says yes, which ends such a sign-in at once). An app of its own sessions opts in with
  `ISignInAppSessions.AcceptsRestricted` and `AddRestrictedDerivedAsync`; the library's accounts accept it. Such a session is never
  fresh, ends with the source's session and at the next normal sign-in there. Older sides keep refusing.
- **Shared sign-in on a server (a migration for every linked app).** `app_link_source` has the new column `same_server_link_id`. In
  the server mode the sign-in runs only over a link marked there for that very link; a connect through the web clears the mark.
  Root's pairing sets it.
- **Sign-in at the house (`Auth.SignInAtHouse`; a migration for every app with the Auth area).** `owner_account` has the new column
  `sign_in_at_house`. The setting (only from the environment or the installation settings) and the column are two marks, and either
  alone closes the app's own door: no setup, no setup code, no password sign-in, no session opened with a password. The setting needs
  `AppLink.LinkedEnabled`. The session state says `signInAtHouse`. In such a session every route
  with `RequireFreshOwnerSignIn` or `RefusedAtHouse` (step-up, password change, disconnect of the source among them) answers 403 with
  `X-Kc-Fresh-Sign-In: not-from-here`; an app marks its own sensitive routes that ask for no fresh sign-in with `RefusedAtHouse()`. Without both marks the own door stays as it was (the restricted session above is the one change that needs none). Root's pairing sets the column.
  Token creation (MCP) is refused there too, and no setup authenticator is offered. **Breaking:** `IOwnerAccountRepository` has the new
  member `MarkSignInAtHouseAsync` without a default: an app with its own implementation of the interface adds it. The linked sign-in card offers no own password there.
- **Sign-in contract: an app without a door of its own (breaking for harnesses).** `ISignInAppSessionsHarness` has the new members
  `HasOwnDoor`, `OwnWay`, `SetHouseMarksAsync`, `OwnDoorAcceptsAsync` and `IsRestrictedAsync`, all without a default; each way an app declares shut
  (`SignInOwnWay`: sign-in, proof, recovery code, setup, passkey) is taken with the same credential: accepted without a mark of the
  house, refused with each mark and both. Without a door of its own an app may declare no way open.
- **McpClient: no plain http in server mode (behaviour change).** A loopback http address is refused when it is saved
  (`HttpNotOnServer`) and when a connection is opened, so a stored one stops connecting: any program on the server can listen on
  such a port. Mode Local is unchanged. The settings answer carries `plainHttpAllowed`; the card shows its server texts and
  says of a stored http connection that its address has to change to https.
- **Server setup:** a line of `/etc/hosts` with a comment glued to a listed name leaves the unit's file too.
- **Sign-in only (`AppLink.SignInOnlyEnabled`, `CogiArtCommonAreas.SignInOnly`).** For an app with sessions of its own that takes
  nothing but the sign-in; it may be a source itself. The app registers `ISignInAppSessions` before `AddCogiArtCommon`, maps
  `MapCogiArtCommonSignInOnly`, calls `SignInSessionKeeper.HoldsAsync` on every request of every session, adds a migration for the
  new tables, and runs `SignInAppSessionsContract.CheckAsync` in its own tests. "Signed out everywhere" signals less than 30 seconds
  apart count as one. In the server mode a sign-in still refuses to start. It does not connect by itself (no pairing yet).
  Apps with `LinkedEnabled` change nothing and need no migration.
- **AppLink: the consent for the shared settings names what is shared.** The tick of a new code lists only the parts this app offers
  (name and picture only with a profile), says that the word list may contain names of people, mentions cloud services only with
  speech input and is missing when there is nothing to share. It stays preselected.
- **McpClient: one running job per connection and run.** Common keeps only one; any other Ok result of the same connection ends it.
  An app therefore calls no other tool of that connection between two questions, or the wait ends with `NoRunningJob`.
- **McpClient: `BeginRun(bool foreignContent)`** (breaking): the app says at the start whether the conversation already holds content
  that is not the owner's own words; an app that cannot tell says true. Another server answering under a connection's address switches
  "can pass things on" on again.
- **McpClient: `run.PollJobAsync(toolKey)`** asks about a job that still runs without a confirmation: the only argument is the job id
  the library read from the last result of the same connection. A reading tool set to Allowed only; at most 60 questions and 15
  minutes per job. Questions have their own budget, `McpClient.MaxJobPollsPerRun` (default and most 120, an app can only lower it),
  one count per run for all jobs; they take no tool call. An answer to a question can end its job, never start or renew one.
  Apps give the model only the last answer of a job, not the ones in between. An error answer to a question ends the job. A
  question the caller cancels after it was sent has no log row (as for every reading call) and has used its share of the budget. New outcomes `PollNotAllowed`, `NoRunningJob`, audit kind `JobPolled`.
- **McpClient: `NoRunningJob` does not mean finished.** It only says that there is nothing to ask about. Report success only when
  the last answer says so in so many words.
- **McpClient: nothing in an answer gets past the log.** A result without content or with empty entries is taken as cut off. Any
  other failure while an answer is processed is logged as a call that failed: `OutcomeUnknown` for a writing tool, `ProtocolError`
  for a reading one.
- **McpClient: results that cannot be read.** Structured content with a double key or half a surrogate pair is left out instead of
  failing the call, and such a text names no job.
- **McpClient: tools that reach outside (behaviour change, on for every connection).** Once a run carries foreign content, a call to a
  connection that can pass things on waits for the owner, also a read-only `Allowed` tool. Every tool call marks the run, so from the
  second call on such a connection asks, until the owner turns its switch off. Apps: add a migration (nullable column
  `mcp_client_connection.reaches_outside`), call `run.MarkForeignContent()` for pasted, remembered and carried-over text, and show
  `McpClientPendingCall.Reason` on the confirmation card. A loop that polls another app's tool with `CallToolAsync` (a job waiter) asks too unless that
  connection is switched to stay inside. Breaking for apps that
  build these themselves: `McpClientPendingCall` has a new required constructor parameter `Reason`,
  `McpClientConnectionSummary` a new one `ReachesOutside`; in the UI `McpClientConnection` and `AddMcpClientConnectionRequest` have the
  required field `reachesOutside` and `McpClientPageService.add` a required fifth parameter. New: `MCP_CLIENT_CONFIRM_REASON_KEYS`,
  the audit kind `OutwardSwitchedOff` (the owner switched the guard of a connection off). An app that cannot tell whether a
  conversation holds foreign text marks the run. **Ratio:** its own flag for foreign content decides no tool call (it is shown and
  read out) and stays as what carries the fact from one run to the next, because runs expire here; no second rule about tool calls
  remains. Ratio passes the flag to `BeginRun` and calls `run.MarkForeignContent()` when text is pasted or remembered later;
  its job waiter uses `run.PollJobAsync`. What
  Ratio shows about where text came from stays.
- `options.Mcp.ServerAccess` (server mode): `Closed` or `ThisMachine` answer 404 on the MCP route before the sign-in; the default
  `AsRouted` changes nothing. An app with a gate of its own can drop it.
- `deploy/server`: `SAME_SERVER_PATHS` in app.conf, paths only programs of the server itself reach; `PRIVATE_HOSTS` (a hosts file
  of the unit alone) and `DB_CONNECTION_LIMIT`; the owner command prints without information log lines; `build-release.sh` builds
  every app's release. An installed app takes a changed app.conf or unit only by another run of `setup.sh`, and
  `install-release` says so. Beside `DB_CONNECTION_LIMIT` the env file needs `Maximum Pool Size`.
- `McpClient.HttpsHostsOnThisMachine` also holds https to port 443.
- `McpClient.HttpsHostsOnThisMachine` (default off): the listed https hosts must resolve to loopback at every connect.
- A refused theme or language write goes back to what was shown before, is not sent again and names the reason. `GET api/session` names a restricted
  session (`recoveryRestricted`, only when true) and the app frame says so above the page.
- AI settings: the empty status line takes no room and the cards follow the grid spacing.
- When source and linked app both have this version, the local service is added at the next check without a question and can
  become the default model; an own entry that is in use stays protected.
- The same-computer file holds the link too (80 bytes) and counts only for requests over that link; "same computer" means exactly
  the same user profile.
- A model service on loopback (127.0.0.1, ::1, localhost) of the source is shared with a linked app that proves to run on the same
  computer: it writes a file into the user profile (`CogiArt/same-machine`) and the source answers with an HMAC of it. Both sides
  need this version. It works only when the link was made over a loopback source address, both apps run under the same user account
  and neither runs in the server mode. LAN addresses stay at the source as before.
- While providers come from a linked app, the providers card lists the shared ones and those in use; the others stand, without a
  warning, in a closed part "A provider of this app only".
- `deploy/server`: shared server scripts (setup, release install with rollback, backup, restore) driven by one `deploy/app.conf` per app; see `deploy/server/README.md`.
- The last jump of the shell wins also between an entry and a section; a failed answer is named only for the jump asked last.
- A sign-in refused because too many are open says so.
- The own-proof dialog asks for a code only while an authenticator is set up (it reads `GET api/session/second-factor`); the button
  of a device pairing reads like the button of the device card. File inputs no longer look disabled, and checked boxes, switches, radios and sliders keep their own look. German says "Authenticator-App".
- With `OwnProofPerAction`, `POST api/session/password` needs no `currentPassword`: a password page asks the current one only without
  the proof. It names its request with `ownProofContext(KC_OWN_PROOF_ACTIONS.passwordChange)`.
- Only Home has to change; Dictor and Ratio keep sending `currentPassword` (400 without it). An app that still sends it with the proof
  keeps working and asks twice.
- A new password of the wrong length that comes with a proof is refused before the authenticator code is used up.
- A password change stores only while the checked password is still the stored one (409 otherwise);
  `IOwnerAccountRepository.SavePasswordAsync` takes the checked hash first.
- `IAppLinkSharedSectionStore` has `ChangeLocalAsync`; an own implementation or test fake needs it.
- Apps say "Authenticator-App" in their own German texts too (Home four places, Dictor three and one in `docs/mcp-setup.md`).

## Unreleased (a locked input hears no interruption)

- While `microphoneLocked` of the bar is true, speech interruption does not listen; a running listening ends at once
  (`SpeechInputController.lockMicrophone`), and no recording begins: a permission still being asked is given up. A recording that
  already runs goes on; a click on the microphone ends it. A test fake of the speech controller needs this method.

## Unreleased (instance proof for the desktop shell)

- `app.MapCogiArtCommonInstanceProof(dataFolder)`: the anonymous `GET api/instance/ping?nonce=<64 hex>` and the file
  `<dataFolder>/instance-secret` (hex, new at every start, current user only), written once the app listens (503 until then), so a second start that cannot take the port leaves it alone; a folder that
  cannot be written still fails the start; 404 from elsewhere,
  through a proxy and in the server mode. Same contract as Dictor's.
- Dictor: replace `InstanceSecret` and the ping action by this call; `busy` stays in Dictor. `Security:InstanceSecretPath` has no
  counterpart: the file is always below the data folder. Remove it from `WindowsServiceStartCheck.PathKeys` and the test factory too.
- Ratio and Home: add the call, and add `GET api/instance/ping` to the test of anonymous endpoints.
- Test factories must set the data folder to a temporary folder, otherwise every test run overwrites the instance secret of the
  running app (Dictor and Ratio do not set `DataRoot` today).

## Unreleased (a provider rests after its address moved)

- A check of the source that runs by itself (also "check now") and moves a provider's scheme, host or port outside this machine,
  or adds such a provider, makes it rest: no client is built for it (chat, correction, post-processing, cloud speech, model
  list) and no other model stands in for a task's. Connecting and "use these" rest nothing; providers stored before this version count
  as confirmed.
- New route `POST api/app-link/source/confirm-host` `{providerId, host}` (owner, own proof like "apply", not for a recovery session, one sign-in log row); apps add it to their route tables. `GET api/app-link/source` carries `resting`. Speech status reason `ProviderResting`.
- Addresses of the home network rest too; only addresses of this machine never do. A provider the owner changes, deletes or takes
  over no longer rests; a switched-off one is not named. Model list and test call name "rests" as their own reason.
- `LlmProviderFactory.CreateProvider` is now `CreateProviderAsync`; `ILlmProviderRest` says what rests. Apps do not call it
  themselves.
- `KcItemJumpService.receive` needs `signedIn` where the app has a sign-in. A failed jump to an entry is said as a toast.
- After a provider moved, the owner confirms twice, the provider and then cloud speech; that is meant.

## Unreleased (sign-in attempts per caller)

- A caller address has at most three open sign-in attempts (its oldest gives way); nobody else's is dropped for it. When all ten places
  are taken, `start` refuses with reason `too-many`.

## Unreleased (jump to one entry of an app)

- `KcItemJumpService` (`@cogiart/common/frame`): `offered()` and `jump(role, item)` ask the shell for an entry of another app (only with
  the marker property `openItem`; `item` is a GUID in lower-case hex). An app that shows entries calls
  `receive(item => address, { signedIn })` in its main window: the library keeps the last entry over an in-app sign-in (shown after the
  next navigation made signed in) and leaves the page where unsaved input is.
- `KcShellMessage` of type `open` also has `page: 'item'` with `item` and no `top`; code that reads `open` messages narrows by `page`.

## Unreleased (house: neutral frame, unknown apps, bar and card inputs, strict CSP)

- `kc-app-frame`: `role` is optional; without it the frame is neutral (no role colour, no app icon).
- `parseShellMessage`: narrow `KcShellRole.role` with `isKcShellAppRole` before using it as a bar role. It keeps a roles entry of an app this version does not know, so its reported name can be shown (`KcShellRole.role` is any string).
- `kc-bar`: new input `showSend` (default true); `showConversation` hides the conversation button.
- `kc-setup-card`: new input `hideLinkSetupCode` (default false): no field for a code from the setup link until a call is refused.
- `SpeechInputController.choiceNeeded` (fakes need it): without a local service and nothing chosen the microphone leads to the settings, also from a task field (`consent`, `noLocalService` of the hint).
- `GET api/speech/status`: without a local service the reason is `NoLocalService` while nothing is chosen and `NotConfigured` once the owner switched speech off; `cloudConsentNeeded` is true only when the recognition waits.
- Existing linked apps: cloud correction stops until the owner agrees to its provider and host.
- `CloudSpeechProviders.EffectiveRecognitionModelAsync` is removed.
- Font Awesome writes no style element any more (`autoAddCss` off): `kc-global.scss` and `kc-adopt.scss` carry the icon rules themselves (`kc-icons.scss`, copied from Font Awesome, no package path). An app that loads neither must load the rules itself.
- The file button follows the theme.
- A fake of `SpeechInputController` in an app's tests needs `consentNeeded`.

## Unreleased (cloud use: provider and host, nothing by itself)

- **Behaviour change:** without a local speech service no cloud model is taken by itself any more, not on a new installation, not
  after disconnecting or when sharing ends. Speech stays off until the owner chooses a cloud model.
- Shared settings: a cloud service is its provider and the host of its stored address, no model. Every one of them waits for the
  owner's consent in this app, also one the app already used itself. **Existing connections with cloud recognition are asked again.**
- New routes: `POST api/speech/settings/cloud-consent` (agree) and `DELETE api/speech/settings/cloud-consent` (take back), both
  "Write". Apps update their route tables. Questions and agreed services carry `host`.
- The proof dialog and the default-model question show the host on a line of its own (`KcOwnProofAction.host`; `ownProofTarget` returns name and host apart); `POST api/app-link/source/default` expects `host`. Connecting a source names the host of the link code; a refused pairing code for a missing proof says so.
- The bar says on the microphone that speech input needs the owner's permission and leads to the settings; the card shows the host, takes consent back and offers the cloud services where there is no local one.
- Where the own choice goes to the same cloud provider and nobody agreed to its host, speech is off (also after taking consent back). Consents are kept over a disconnect. Hosts and addresses shown for a confirmation are in their ASCII form (`KcDisplayHost`, `kcDisplayAddress`). Disconnecting does not adopt a cloud model nobody agreed to.
- `IAppLinkSharedSectionStore` has `ReadLocalAsync`; `ClearAsync` keeps the local sections.
- An own cloud recognition choice is bound to the provider and its host wherever the app has the app-link store (`AddCogiArtCommonAppLinkLinked`), connected or not: **an existing own cloud choice is off after raising the version until the owner agrees once**, and again after its address moves (a background sync can do that).
- Choosing a cloud model is that agreement: `GET api/speech/settings` names `cloudModelHosts`, and a `PUT` that chooses a cloud model (another one than stored, or with which speech is switched on again) sends `recognitionHost`; another or no host is a 409, a session opened with a recovery code gets 403 for a new one, and it is one sign-in log row. Saving anything else answers no open question.
- While an own choice waits, `GET api/speech/settings` still shows it as stored; `status` says `cloudConsentNeeded`.
- An agreement holds for the same provider and host also when another source shares it.
- Adopting keeps an own cloud choice the owner agreed to.
- `ISpeechCorrectionModel.CloudService` is now a `SpeechCloudService(Name, Host)`.

## Unreleased (hand-over)

- A recognition given up while forwarding (cancel, language change) counts as lost: the typed part is no longer sent alone.

## Unreleased (own proof: review fixes)

- A sign-out closes the proof dialog and gives up waiting requests.
- The server log names the route of a proven or refused action. Revoking and removing name their target in the dialog; pairing a device has its own words.
- A code used already is named as such (`codeUsed`, only after the right password); it still counts as a failed attempt.
- A request is proven once, also when several parts ask. `Auth.OwnProofPerAction` without `Auth.Enabled` stops the start.
- A missing or given-up proof says "proof needed" everywhere, also when adding an AI provider (no longer "already exists"); an import
  ends at the first such refusal.
- The proof dialog names the action and its target, and its button carries the action's name. `KC_OWN_PROOF_ACTION` now holds a
  `KcOwnProofAction` (`text`, `button`, `target`, `lines`), see `KC_OWN_PROOF_ACTIONS` and `ownProofContext`; only one dialog is
  open at a time.

## Unreleased (shared speech needs consent for a new cloud service)

- A linked app no longer takes a cloud recognition model or a cloud correction model from the shared speech settings by itself. If it
  did not send recordings or text to that service before, its own choice stays until the owner agrees in its speech settings, naming
  the service. Status and settings answers carry `cloudConsentNeeded` / `cloudQuestions` only while something waits. New route
  `POST api/speech/settings/cloud-consent`. Every agreement is one sign-in log row. `POST app-link/source/default` now also names the
  provider of the offered model (`provider`) and answers 409 when it differs. No migration. `ISpeechCorrectionModel.CloudService` says where a model sends text; a model
  of an app that does not say counts as a cloud service.

## Unreleased (one outline with a house)

- With a house and `sharedInHouse` on the frame, `kc-app-sections` shows only the own section: the shared part ("For all apps", `kcSectionAll`) and the rows of
  the other apps are gone there, so appearance and language are only in the house. Without a house nothing changes. The
  projected `kcSectionAll` content is still created (not shown).
- A second click on the settings section that is already open scrolls to it again.

## Unreleased (S1: own proof per action)

Everything below needs the new option `Auth.OwnProofPerAction` (default off), with one exception. See README section 7/8.

### Behaviour changes without the option

- **Brake of the shared-sign-in sessions** (`stepup:linked`): in the server mode every further lock is now twice as long
  (at most 24 hours) until a success or seven days without a failure.
- The hourly sweep also deletes the step-up and password-change counters of sessions that were revoked or are gone.

### With the option

- A request that needed a fresh sign-in needs `Authorization: KcProof …` (password and authenticator code) instead; answers
  carry `X-Kc-Fresh-Sign-In: proof`. Confirming a new authenticator needs neither.
- Without an authenticator only its set-up is possible (409 `authenticatorRequired` elsewhere).
- Server mode: the session's step-up lock escalates too.
- `POST api/app-link/codes` takes `signIn: true`; the answer lists the `rights` of the code; the client list carries `signIn`.
- AI changes without proof are recorded (sign-in log kind 10002); proofs as kind 10001.
- UI: add `kcOwnProofInterceptor` to the app's `HttpClient`.

## Unreleased (R1)

### Behaviour changes

- **Sign-in of a linked app:** while it waits for the person it offers "Use your own password"; without any link the password
  field shows at once and is no longer called "emergency password". The person's own choice is the new phase
  `KcSignInPhase.OWN_CHOSEN` (not `OWN_SIGN_IN`, which still means the source cannot be used) with a way back.
- **Step-up of a session of the shared sign-in:** all such sessions also share one brake (`stepup:linked`), and a wrong own
  password also counts on the password way (`pw:global`, `pw:ip`).
- **Routes that appear on their own** (not opt-in) with the maps an app already calls: `GET api/app-link/sign-in/source`
  (anonymous, part of `MapCogiArtCommonSignInLinked`) and `POST api/app-link/source/adopt` (fresh sign-in, part of
  `MapCogiArtCommonAppLinkLinked`).
- **AI dialogs:** add, edit and web-search adoption ask for the confirmation inline and go on with the inputs kept.
- **Adding and redirecting an AI provider needs a fresh sign-in.** With the library's Auth area, `POST api/llm/providers` and a
  `PUT api/llm/providers/{providerId}` that sends a new key or a different address answer 403 with `X-Kc-Fresh-Sign-In: required`
  when the sign-in is older than the step-up window. Switching, renaming, deleting, the models and the default model are unchanged.
  An app without the library's Auth area is unchanged and demands this in its own endpoint callback if it wants it.

- **Hand-over with a failed recording:** when the recording or its recognition fails while a hand-over waits for it (Enter or
  role symbol), nothing is handed over or switched; the typed text stays and the bar says why (`speech-failed`). Before, the
  typed part went alone and the spoken part was lost. Nothing said still hands over the typed part.
- **Adopt** (`POST api/app-link/source/adopt`, body `{"providers":[{"providerId","address"}]}`): for an app without usable providers
  of its own that takes over the source's place. The chosen copies, named with the address shown, become own entries; the other
  copies are deleted (a default model among them moves to a usable kept one; task choices on them fall away); speech settings
  (without the device's switch for reading aloud), names and profile go into the own stores; the link is removed and signed off.
  All in one transaction. Answers like disconnect: 204, or 200 `{"stillListedAtSource":true}`. An empty choice is refused while
  there are copies.

### New, opt-in

- **Library source ports** (`services.AddCogiArtCommonLibrarySourcePorts()`): a source that keeps its providers in the library's tables
  and uses the Auth area needs no own `ISharedAiProviderReader` and `IAppLinkEvents`. A connecting app is written to the sign-in log
  as the new kind `AppConnected` (10000).
- **Settings-only speech** offers the local recognition models also without a local service of its own.
- **One settings page with a house:** an app names its settings sections to the frame (`settingsSections`); they are reported with
  `group: "settings"`, and house and app show one outline with the common points and the sections of the app in focus. Such an app
  no longer needs its own settings as a rail page. `KcHouseFront` has `sections` and `items` holds pages only. Labels with
  reading-direction marks are refused.
- **Profile area** (`options.Profile.Enabled = true`, `CogiArtCommonAreas.Profile`, `MapCogiArtCommonProfile`): stores name and
  picture, offers them as the source's profile section (an app's own `ISharedProfileReader` stays). Adds the table `owner_profile_setting`,
  so switching it on needs a migration. Default off.
- **Speech settings only** (`options.Speech.SettingsOnly = true`): settings, glossary, status and voice stay (the answer says `settingsOnly`, the settings card then shows no status; a house does not place the voice and microphone test cards); no recognition and no
  read-aloud route is mapped and no speech model is installed. Default off.

### API of the libraries

- `SpeechInputController` has `failures()` (stand-ins that are handed over need it).
- `KcShellBridgeService` has `hasHouse()` and `nav` (stand-ins need them).
- `KcLinkedSignInService` has `connection`, `loadSource()` and `useOwnPassword()` (stand-ins need them).
- `KcShellRoleName` and `KcBarRoleName` include `research`.
- Now nullable: `KcHandOver.from`, and `from`, `self`, `section`, `role` of the shell messages.
- `IAppLinkLinkedStore` has two new required methods: `Remove(providers, models)` and `BeginTransactionAsync`.
- `safe-web-address.helper` moved from `llm/shared` to `core/web-address`.

### When raising an app

- **Dictor:** `AnonymousEndpointGuardTests` (the new anonymous route) and the stand-in `linked` in `login.component.spec.ts`; the new
  routes belong in `docs/api.md`.
  The new phase `OWN_CHOSEN` needs a case in `bar.component.ts` (`signInRow`), else it falls to "opening".
- Every app: code that shows its own sign-in form on `OWN_SIGN_IN` must also do so on `OWN_CHOSEN`; microphone stand-ins that
  are handed over need `failures()`.
- **Ratio:** `hasHouse` in `fake-shell-bridge.testing.ts`; `BAR_ROLE_RING` in `bar-page.constants.ts` knows three roles only and
  needs `research` before the fourth app is shown.
