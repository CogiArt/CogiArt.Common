export interface BarGalleryShot {
  readonly file: string;
  readonly theme: string;
  readonly hint: boolean;
  readonly narrow: boolean;
}
export interface BarGalleryOptions {
  out: string;
  skipBuild: boolean;
}
export const DEFAULT_OUTPUT_DIRECTORY: string;
export const GALLERY_PAGE_PATH: string;
export const BAR_GALLERY_SHOTS: readonly BarGalleryShot[];
export function shotPath(shot: BarGalleryShot): string;
export function parseArguments(argv: readonly string[]): BarGalleryOptions;
