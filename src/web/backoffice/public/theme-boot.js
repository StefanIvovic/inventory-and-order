(function () {
  var modes = { light: 'light', dark: 'dark', system: 'light dark' };
  var palettes = ['azure', 'blue', 'cyan', 'green', 'violet', 'magenta', 'rose', 'orange'];
  var mode = 'system';
  var palette = 'azure';
  try {
    var choice = JSON.parse(window.localStorage.getItem('backoffice.theme') || 'null');
    if (choice && typeof choice === 'object' && !Array.isArray(choice)) {
      if (Object.prototype.hasOwnProperty.call(modes, choice.mode)) {
        mode = choice.mode;
      }
      if (palettes.indexOf(choice.palette) !== -1) {
        palette = choice.palette;
      }
    }
  } catch (error) {
    mode = 'system';
    palette = 'azure';
  }
  document.documentElement.style.colorScheme = modes[mode];
  document.documentElement.setAttribute('data-palette', palette);
})();
