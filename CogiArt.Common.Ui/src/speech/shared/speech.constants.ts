// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const MILLISECONDS_PER_SECOND = 1000;

export const SpeechEngine = {
  NONE: 'None',
  LOCAL_STT: 'LocalStt',
} as const;

export const SPEECH_MODEL_POLL_MS = 10_000;

export const RecognitionModel = {
  PARAKEET: 'parakeet-tdt-0.6b-v3-int8',
  RIBBON: 'ribbon-1-int8',
  CLOUD_OPENAI: 'cloud-openai',
  CLOUD_MISTRAL: 'cloud-mistral',
  CLOUD_GROQ: 'cloud-groq',
} as const;

export const VOICE_MODEL_ID = 'supertonic-3-int8';

export const CLOUD_RECOGNITION_MODELS = [
  { id: RecognitionModel.CLOUD_OPENAI, name: 'OpenAI (GPT Transcribe)' },
  { id: RecognitionModel.CLOUD_MISTRAL, name: 'Mistral (Voxtral Mini Transcribe 3)' },
  { id: RecognitionModel.CLOUD_GROQ, name: 'Groq (Whisper Large v3)' },
] as const;

export const SpeechCleanupServiceState = {
  NOT_CONFIGURED: 'NotConfigured',
  UNREACHABLE: 'Unreachable',
  READY: 'Ready',
} as const;

export const SpeechReason = {
  NOT_CONFIGURED: 'NotConfigured',
  UNREACHABLE: 'Unreachable',
  REFUSED: 'Refused',
  CLOUD_KEY_MISSING: 'CloudKeyMissing',
  NO_LOCAL_SERVICE: 'NoLocalService',
  PROVIDER_RESTING: 'ProviderResting',
} as const;

export const SpeechFailureKind = {
  UNREACHABLE: 'Unreachable',
  REFUSED: 'Refused',
  BAD_ANSWER: 'BadAnswer',
  MODELS_INSTALLING: 'ModelsInstalling',
  MODELS_INSTALL_RETRYING: 'ModelsInstallRetrying',
  MODELS_INSTALL_NEEDS_ADMIN_KEY: 'ModelsInstallNeedsAdminKey',
  MODELS_INSTALL_REFUSED: 'ModelsInstallRefused',
  MODELS_NOT_INSTALLED: 'ModelsNotInstalled',
  CLOUD_KEY_MISSING: 'CloudKeyMissing',
  CLOUD_FAILED: 'CloudFailed',
  LOCAL_ONLY: 'LocalOnly',
} as const;

export const SpeechModelInstallState = {
  INSTALLING: 'Installing',
  READY: 'Ready',
  FAILED_WILL_RETRY: 'FailedWillRetry',
  NOT_NEEDED: 'NotNeeded',
  NEEDS_ADMIN_KEY: 'NeedsAdminKey',
  REFUSED: 'Refused',
  NOT_INSTALLED: 'NotInstalled',
} as const;

export const SpeechMissingModelState = {
  MISSING: 'Missing',
  INSTALLING: 'Installing',
  FAILED: 'Failed',
} as const;

export const SpeechModelFailure = {
  SERVICE_ERROR: 'ServiceError',
  UNREACHABLE: 'Unreachable',
  NEEDS_ADMIN_KEY: 'NeedsAdminKey',
  REFUSED: 'Refused',
  UNKNOWN_MODEL: 'UnknownModel',
} as const;

export const SynthesisFailure = {
  NOT_CONFIGURED: 'NotConfigured',
  VOICE_NOT_INSTALLED: 'VoiceNotInstalled',
  MODELS_INSTALLING: 'ModelsInstalling',
  MODELS_INSTALL_RETRYING: 'ModelsInstallRetrying',
  MODELS_INSTALL_NEEDS_ADMIN_KEY: 'ModelsInstallNeedsAdminKey',
  MODELS_INSTALL_REFUSED: 'ModelsInstallRefused',
  MODELS_NOT_INSTALLED: 'ModelsNotInstalled',
  BUSY: 'Busy',
  UNREACHABLE: 'Unreachable',
  REFUSED: 'Refused',
  BAD_ANSWER: 'BadAnswer',
  REJECTED: 'Rejected',
  NO_LOCAL_SERVICE: 'NoLocalService',
  NETWORK: 'Network',
  OTHER: 'Other',
} as const;

export const SpeechCorrectionOutcome = {
  CORRECTED: 'corrected',
  UNCORRECTED_TIMEOUT: 'uncorrected-timeout',
  UNCORRECTED_ERROR: 'uncorrected-error',
  SKIPPED: 'skipped',
} as const;

export const SpeechLimits = {
  MAX_AUDIO_BYTES: 10_485_760,
  RECORDING_MAX_MS: 5000,
  TARGET_SAMPLE_RATE: 16_000,
  LEVEL_BAR_COUNT: 10,
  LEVEL_FLOOR_DB: -60,
  LEVEL_FULL_DB: -10,
  CAPTURE_BUFFER_SAMPLES: 2048,
} as const;

export const RecordingLift = {
  LEVEL_QUANTILE: 0.995,
  MIN_LEVEL: 0.004,
  QUIET_LEVEL: 0.03,
  LIFT_BELOW_LEVEL: 0.1,
  TARGET_LEVEL: 0.35,
} as const;

export const AUDIO_MONO_CHANNELS = 1;
export const AUDIO_FIRST_CHANNEL = 0;
export const WAV_MEDIA_TYPE = 'audio/wav';
export const SPEECH_LANGUAGE_PARAMETER = 'language';
export const SPEECH_CORRECT_PARAMETER = 'correct';
export const SPEECH_LOCAL_ONLY_PARAMETER = 'localOnly';
export const DEFAULT_AUDIO_DEVICE_ID = 'default';
export const SPEECH_RECORDING_SECONDS = SpeechLimits.RECORDING_MAX_MS / MILLISECONDS_PER_SECOND;
