// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

declare const audioDeviceLabelBrand: unique symbol;

export type AudioDeviceLabel = string & { readonly [audioDeviceLabelBrand]: true };
