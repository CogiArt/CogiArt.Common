// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Adds the demo's request header to every API call; the demo API refuses a write without it. It stands for the header or cookie
 * check a real app adds, and shows that the library's calls go through the app's own HttpClient and interceptors.
 */
import { HttpInterceptorFn } from '@angular/common/http';
import { DEMO_REQUEST_HEADER, DEMO_REQUEST_HEADER_VALUE } from './demo.constants';

export const demoRequestInterceptor: HttpInterceptorFn = (request, next) =>
  next(request.clone({ setHeaders: { [DEMO_REQUEST_HEADER]: DEMO_REQUEST_HEADER_VALUE } }));