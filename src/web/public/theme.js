// shows the theme and main color that this browser showed last, before anything is visible; when the user is known, src/shared/preferences/appearance.ts takes over
// a file of its own, because the Content-Security-Policy refuses scripts inside index.html
try {
  for (const name of ['theme', 'mainColor']) {
    const value = localStorage.getItem(name)
    if (value) document.documentElement.dataset[name] = value
  }
} catch {
  // the browser doesn't allow reading it: the page starts with the defaults
}
