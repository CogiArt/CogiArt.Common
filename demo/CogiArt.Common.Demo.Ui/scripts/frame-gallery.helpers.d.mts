export interface FrameGalleryShot {
  readonly file: string;
  readonly theme: string;
  readonly role: string;
  readonly path: string;
  readonly width: number;
  readonly height: number;
  readonly narrow: boolean;
}
export interface FrameGalleryOptions {
  out: string;
  skipBuild: boolean;
}
export const DEFAULT_OUTPUT_DIRECTORY: string;
export const NARROW_PAGE_PATH: string;
export const FRAME_GALLERY_SHOTS: readonly FrameGalleryShot[];
export function shotPath(shot: FrameGalleryShot): string;
export function narrowWrapperPage(src: string, width: number, height: number): string;
export function parseArguments(argv: readonly string[]): FrameGalleryOptions;
