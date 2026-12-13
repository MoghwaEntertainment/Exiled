(() => {
  const el = id => document.getElementById(id);
  const frames = Array.from({ length: 40 }, (_, i) => {
    const image = new Image();
    image.src = 'Film/' + String(i).padStart(3, '0') + '.jpg';
    return image;
  });
  let playing = !matchMedia('(prefers-reduced-motion: reduce)').matches;
  let rate = 1, position = 0, lastTime = null, timer = 0;

  function show() {
    const i = Math.floor(position);
    el('wall').src = frames[i].src;
    el('frame').value = i;
    el('count').value = (i + 1) + ' / ' + frames.length;
    el('moment').textContent = i < 21 ? '벽 짚기' : i < 26 ? '벽 밀어내기' : '공중으로 이동';
    el('play').textContent = playing ? '일시정지' : '재생';
  }

  el('play').onclick = () => {
    cancelAnimationFrame(timer);
    playing = !playing;
    lastTime = null;
    if (playing) timer = requestAnimationFrame(tick);
    show();
  };
  el('slow').onclick = () => {
    rate = rate === 1 ? .5 : 1;
    el('slow').textContent = rate === 1 ? '0.5배속' : '1배속';
  };
  el('frame').oninput = e => {
    cancelAnimationFrame(timer);
    playing = false;
    position = Number(e.target.value);
    show();
  };

  function tick(time) {
    if (!playing) return;
    const previous = Math.floor(position);
    const elapsed = lastTime === null ? 0 : Math.min(100, time - lastTime);
    lastTime = time;
    position = (position + elapsed * .03 * rate) % frames.length;
    if (Math.floor(position) !== previous) show();
    timer = requestAnimationFrame(tick);
  }
  show();
  if (playing) timer = requestAnimationFrame(tick);
})();
