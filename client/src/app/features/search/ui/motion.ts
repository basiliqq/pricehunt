/**
 * True when the user has asked the operating system for less motion.
 * Safe where `matchMedia` does not exist, such as a test or server environment.
 */
export function prefersReducedMotion(): boolean {
  return typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;
}
