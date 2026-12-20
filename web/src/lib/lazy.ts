/**
 * Sets an SVG <image>'s href once it comes near the screen. SVG images have no loading="lazy", and a
 * long route would otherwise ask the server for every poster at once.
 */
export function lazyHref(el: SVGImageElement, url: string) {
  let current = url;
  let near = false;
  const show = () => {
    near = true;
    el.setAttribute('href', current);
  };
  const update = (next: string) => {
    if (next === current) return;
    current = next;
    if (near) show();
  };
  if (typeof IntersectionObserver === 'undefined') {
    show();
    return { update };
  }

  const seen = new IntersectionObserver(
    (entries) => {
      if (!entries.some((e) => e.isIntersecting)) return;
      seen.disconnect();
      show();
    },
    { rootMargin: '600px 0px' },
  );
  seen.observe(el);
  return { update, destroy: () => seen.disconnect() };
}
