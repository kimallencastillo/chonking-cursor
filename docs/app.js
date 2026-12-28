// The website's pet. It behaves like the app: the rules below follow CatForm.Step in ChonkingCursor.cs,
// and the pictures in pets/ are drawn by the app's own code (tools/export-site.sh).
(function () {
  "use strict";

  const site = window.SITE;
  const [frameW, frameH] = site.frame;
  const W = 88, H = 70, FEET = 60; // The app's canvas, and the line the feet stand on.
  const acts = ["lick", "scratch", "play", "knock", "stretch"];
  const actSeconds = [3.5, 2.6, 4.5, 4.2, 2.4];
  const ROLL = 2.6;
  const reduced = matchMedia("(prefers-reduced-motion: reduce)");

  const $ = (selector) => document.querySelector(selector);
  const $$ = (selector) => [...document.querySelectorAll(selector)];

  // ---- Settings, remembered in this browser. ----
  const settings = { pet: "orange-tabby", size: 1.5, sound: false, pointer: true, typing: true, names: {} };
  try { Object.assign(settings, JSON.parse(localStorage.getItem("chonking") || "{}")); } catch { /* private window */ }
  const petBySlug = (slug) => site.pets.find((p) => p.slug === slug);
  let pet = petBySlug(settings.pet) || petBySlug("orange-tabby");
  let paused = reduced.matches;
  const nameOf = (animal) => settings.names[animal.slug] || animal.name;

  function save() {
    try { localStorage.setItem("chonking", JSON.stringify(settings)); } catch { /* private window */ }
  }

  // ---- Pictures. ----
  const images = new Map();
  function load(url) {
    let image = images.get(url);
    if (!image) {
      image = new Image();
      image.src = url;
      images.set(url, image);
    }
    return image.complete && image.naturalWidth ? image : null;
  }

  function sheet(animal, move, faceLeft) {
    const own = faceLeft && (animal.bothSides || move === "sleep" || move === "meow");
    return { url: `pets/${animal.slug}/${move}${own ? "-left" : ""}.webp`, mirror: faceLeft && !own };
  }

  // Which picture of a move is showing t seconds into it.
  function frameAt(move, t) {
    const m = site.moves[move];
    let i = Math.max(0, Math.floor(t / m.step));
    if (i < m.frames) return i;
    if (m.loop < 0) return m.frames - 1;
    const first = Math.round(m.loop / m.step);
    return first + (i - first) % (m.frames - first);
  }

  // Draws a pet; returns false while its picture is still on the way.
  function draw(context, animal, move, t, faceLeft, x, y, w, h) {
    const source = sheet(animal, move, faceLeft);
    const image = load(source.url);
    if (!image) return false;
    const i = frameAt(move, t);
    context.save();
    if (source.mirror) { context.translate(x + w, y); context.scale(-1, 1); } else context.translate(x, y);
    context.drawImage(image, (i % site.columns) * frameW, Math.floor(i / site.columns) * frameH, frameW, frameH, 0, 0, w, h);
    context.restore();
    return true;
  }

  // Walking and running are timed by how far the legs have gone, the rest by the clock.
  const byStride = (move, stride) => (move === "walk" || move === "run")
    ? ((stride % (2 * Math.PI)) / (2 * Math.PI)) * site.moves[move].frames * site.moves[move].step + 1e-6
    : null;

  function preload(animal) {
    for (const move of ["sit", "stand", "walk", "run", "pounce"]) load(sheet(animal, move, false).url);
  }

  // ---- Sounds. ----
  const voices = new Map();
  function speak() {
    let voice = voices.get(pet.sound);
    if (!voice) voices.set(pet.sound, voice = new Audio(`sounds/${pet.sound}.wav`));
    voice.currentTime = 0;
    voice.play().catch(() => { /* the browser wants a click first */ });
  }

  // ---- The follower. ----
  const canvas = $("#pet");
  const screen = canvas.getContext("2d");
  const seconds = () => performance.now() / 1000;

  const mouse = { x: 0, y: 0 }, previous = { x: 0, y: 0 }, last = { x: 0, y: 0 };
  const cat = { x: 0, y: 0 };
  let pose = "sit", poseStart = seconds(), lastActivity = seconds(), lastTick = seconds();
  let faceLeft = false, stride = 0, clicked = false, rollUntil = 0, act = 0, actCount = 0;
  let typing = false, placed = false;
  const typingMouse = { x: 0, y: 0 };
  let mouseSpeed = 0, running = false;
  let turn = 0, heading = 0, still = 0, moving = false;

  function setPose(next) { pose = next; poseStart = seconds(); }

  // Notices when the mouse is being moved round in circles (about two laps).
  function circled(dt, dx, dy) {
    turn *= Math.exp(-dt * 0.3);
    const step = Math.hypot(dx, dy);
    if (step < 4) {
      still += dt;
      if (still > 0.25) { turn = 0; moving = false; }
      return false;
    }
    still = 0;
    const now = Math.atan2(dy, dx);
    if (moving) {
      let delta = now - heading;
      delta -= 2 * Math.PI * Math.round(delta / (2 * Math.PI));
      if (Math.abs(delta) < 2.4) turn += delta; else turn = 0; // A sharp reversal is a zigzag.
    }
    heading = now;
    moving = true;
    if (Math.abs(turn) < 3.4 * Math.PI) return false;
    turn = 0;
    return true;
  }

  // Before the mouse has been seen, the pet waits in the lower right corner.
  function place() {
    cat.x = innerWidth - 90 - 44 * settings.size;
    cat.y = innerHeight - 40;
    mouse.x = cat.x + 30 * settings.size;
    mouse.y = cat.y - 4 * settings.size;
    Object.assign(previous, mouse);
    Object.assign(last, mouse);
  }

  function step() {
    const now = seconds(), dt = Math.min(0.1, now - lastTick), scale = settings.size;
    lastTick = now;

    const moved = Math.abs(mouse.x - last.x) + Math.abs(mouse.y - last.y) > 2;
    if (moved) Object.assign(last, mouse);
    const click = clicked;
    clicked = false;
    if (moved || click) lastActivity = now;
    if (typing && (!settings.typing || Math.abs(mouse.x - typingMouse.x) + Math.abs(mouse.y - typingMouse.y) > 25)) typing = false;

    // Stand beside the pointer, feet level with it, so a paw can reach it.
    const side = mouse.x >= cat.x ? -1 : 1;
    const dx = mouse.x + side * 30 * scale - cat.x, dy = mouse.y + 4 * scale - cat.y;
    const dist = Math.hypot(dx, dy);
    let age = now - poseStart;
    const idle = now - lastActivity;

    const mdx = mouse.x - previous.x, mdy = mouse.y - previous.y;
    Object.assign(previous, mouse);
    mouseSpeed += (Math.hypot(mdx, mdy) / Math.max(dt, 0.001) - mouseSpeed) * Math.min(1, dt * 8);
    // Two different limits, so the pet does not flicker between the gaits.
    if (mouseSpeed > 700 || dist > 420) running = true;
    else if (mouseSpeed < 350 && dist < 120) running = false;

    const walking = pose === "walk" || pose === "run";
    const tapping = pose === "pounce";
    const dizzy = circled(dt, mdx, mdy);

    if (pose === "dizzy") { if (age > 3.2) { running = false; setPose("stand"); } }
    else if (dizzy) { setPose("dizzy"); if (settings.sound) speak(); }
    else if (click) { faceLeft = mouse.x < cat.x; setPose("pounce"); }
    else if (tapping && age < 0.35) {
      // Leap so the paw really lands on the pointer.
      if (age < 0.13) {
        const share = Math.min(1, dt / Math.max(dt, 0.13 - age));
        cat.x += dx * share;
        cat.y += dy * share;
      }
    }
    else if (pose === "roll" && age < ROLL) { /* a roll plays to the end */ }
    else if (now < rollUntil) setPose("roll");
    else if (pose === "meow" && age < 1.0) { /* let it finish */ }
    else if (dist > 8 * scale || (walking && (dist > 3 || idle < 0.25))) {
      if (pose === "sleep" && settings.sound) speak();
      actCount = 0;
      const wanted = running ? "run" : "walk";
      if (pose !== wanted) setPose(wanted);
      const speed = (running ? Math.min(1600, 450 + dist * 4) : Math.min(700, 40 + dist * 4)) * Math.sqrt(scale / 1.5);
      if (dist > 0.5) {
        const move = Math.min(dist, speed * dt);
        cat.x += (dx / dist) * move;
        cat.y += (dy / dist) * move;
      }
      if (Math.abs(dx) > 4) faceLeft = dx < 0;
      stride += dt * (running ? 17 : Math.max(6, Math.min(13, 5 + speed / 60)));
    }
    else if (walking) { faceLeft = mouse.x < cat.x; running = false; setPose("stand"); }
    // Resting: stand, sit, get up to things, get drowsy, sleep.
    else if (tapping) { if (age > 0.9) setPose("stand"); }
    else if (pose === "meow" || pose === "roll") { setPose("sit"); poseStart -= 0.35; }
    else if (pose === "stand" && age > 1.6) setPose("sit");
    else if (acts.includes(pose)) {
      if (age > actSeconds[acts.indexOf(pose)]) { setPose("sit"); poseStart -= 0.35; }
    }
    else if (pose === "sit" && age > 2.6 && actCount < 3) {
      act = (act + 1 + Math.floor(Math.random() * 2)) % acts.length;
      actCount++;
      setPose(acts[act]);
    }
    else if (pose === "sit" && age > 2.6) setPose("lie");
    else if (pose === "lie" && age > 1.0) setPose("sleep");

    paint(now);
  }

  function paint(now) {
    const ratio = devicePixelRatio || 1;
    const w = W * settings.size, h = H * settings.size;
    const pw = Math.round(w * ratio), ph = Math.round(h * ratio);
    if (canvas.width !== pw || canvas.height !== ph) {
      canvas.width = pw; canvas.height = ph;
      canvas.style.width = `${w}px`; canvas.style.height = `${h}px`;
    }
    // Kept inside the window, so it is never lost off an edge.
    const x = Math.max(0, Math.min(innerWidth - w, cat.x - w / 2));
    const y = Math.max(0, Math.min(innerHeight - h, cat.y - (h * FEET) / H));
    canvas.style.transform = `translate(${x}px, ${y}px)`;
    const t = byStride(pose, stride) ?? now - poseStart;
    const source = load(sheet(pet, pose, faceLeft).url);
    if (!source) return; // Keep the last picture until the next one has arrived.
    screen.clearRect(0, 0, pw, ph);
    draw(screen, pet, pose, t, faceLeft, 0, 0, pw, ph);
  }

  // ---- The preview at the top, and the tricks. ----
  const stage = $("#stage"), stageContext = stage.getContext("2d");
  const show = [["sit", 3.5], ["walk", 3], ["stand", 1.5], ["run", 2.5], ["roll", ROLL], ["sleep", 3.5]];
  const showLength = show.reduce((sum, [, length]) => sum + length, 0);
  let showStart = seconds();

  const tricks = $$(".tricks canvas").map((element) => {
    element.width = frameW; element.height = frameH;
    element.setAttribute("aria-hidden", "true");
    return { element, context: element.getContext("2d"), move: element.dataset.move, visible: false };
  });
  const watcher = new IntersectionObserver((entries) => {
    for (const entry of entries) tricks.find((t) => t.element === entry.target).visible = entry.isIntersecting;
  }, { rootMargin: "150px" });
  tricks.forEach((t) => watcher.observe(t.element));

  function paintCards(now) {
    let t = reduced.matches ? 0.5 : (now - showStart) % showLength, i = 0;
    while (i < show.length - 1 && t >= show[i][1]) t -= show[i++][1];
    const move = show[i][0];
    const time = move === "walk" || move === "run" ? byStride(move, t * (move === "walk" ? 8 : 17)) : t;
    if (load(sheet(pet, move, false).url)) {
      stageContext.clearRect(0, 0, stage.width, stage.height);
      draw(stageContext, pet, move, time, false, 0, 0, stage.width, stage.height);
    }

    for (const trick of tricks) {
      if (!trick.visible || !load(sheet(pet, trick.move, false).url)) continue;
      const m = site.moves[trick.move];
      let at;
      if (trick.move === "walk" || trick.move === "run") at = byStride(trick.move, now * (trick.move === "walk" ? 8 : 17));
      else if (trick.move === "sleep") at = now;
      else at = now % (m.frames * m.step + 0.9); // Plays, holds its last picture a moment, and starts again.
      if (reduced.matches) at = m.frames * m.step * 0.5;
      trick.context.clearRect(0, 0, frameW, frameH);
      draw(trick.context, pet, trick.move, at, false, 0, 0, frameW, frameH);
    }
  }

  function tick() {
    if (!placed) { place(); placed = true; }
    const hidden = paused || document.fullscreenElement;
    canvas.style.visibility = hidden ? "hidden" : "visible";
    if (hidden) { lastTick = seconds(); clicked = false; Object.assign(previous, mouse); Object.assign(last, mouse); }
    else step();
    paintCards(seconds());
    requestAnimationFrame(tick);
  }

  // ---- The controls, a small copy of the manager window. ----
  let dogsTab = pet.dog;

  function sync() {
    if (renaming && renaming !== pet) finishRename(true);
    $$("#sizes .chip").forEach((chip) => mark(chip, Number(chip.dataset.size) === settings.size));
    mark($("#tab-cats"), !dogsTab);
    mark($("#tab-dogs"), dogsTab);
    $("#tab-cats").setAttribute("aria-selected", String(!dogsTab));
    $("#tab-dogs").setAttribute("aria-selected", String(dogsTab));
    $$(".card").forEach((card) => {
      card.hidden = petBySlug(card.dataset.slug).dog !== dogsTab;
      card.setAttribute("aria-pressed", String(card.dataset.slug === pet.slug));
      card.lastChild.textContent = nameOf(petBySlug(card.dataset.slug));
    });
    $("#opt-sound").checked = settings.sound;
    $("#opt-pointer").checked = settings.pointer;
    $("#opt-typing").checked = settings.typing;
    $("#pointer-label").textContent = pet.dog ? "Bone pointer" : "Catnip pointer";
    $("#do-meow").textContent = pet.dog ? "Bark" : "Meow";
    $("#do-meow").disabled = $("#do-roll").disabled = paused;
    $$("[data-pause]").forEach((button) => {
      button.textContent = paused ? "Resume" : "Pause";
      if (button.classList.contains("float")) button.textContent += " pet";
      button.classList.toggle("chosen", paused);
    });
    $("#stage-name").textContent = nameOf(pet);
    $("#voice-title").textContent = pet.dog ? (pet.sound === "husky" ? "Howls" : "Barks") : "Meows";
    canvas.classList.toggle("faded", typing);
    const root = document.documentElement.classList;
    const pointing = settings.pointer && !paused && !document.fullscreenElement;
    root.toggle("pointer-catnip", pointing && !pet.dog);
    root.toggle("pointer-bone", pointing && pet.dog);
    const icon = `img/${pet.dog ? "bone" : "catnip"}-48.png`;
    $("#favicon").href = icon;
    $("#brand-icon").src = icon;
  }

  function mark(element, chosen) {
    element.classList.toggle("chosen", chosen);
    if (element.hasAttribute("aria-pressed") || element.dataset.size) element.setAttribute("aria-pressed", String(chosen));
  }

  function changed() { save(); sync(); }

  // ---- Naming the pet, right under its picture. ----
  const nameInput = $("#name-input");
  let renaming = null;

  function showNameBox(show) {
    nameInput.hidden = !show;
    $("#stage-name").hidden = $("#rename").hidden = show;
  }

  function finishRename(keep) {
    const animal = renaming;
    if (!animal) return;
    renaming = null;
    showNameBox(false);
    if (!keep) return;
    const name = nameInput.value.trim();
    if (name && name !== animal.name) settings.names[animal.slug] = name;
    else delete settings.names[animal.slug];
    changed();
  }

  $("#rename").addEventListener("click", () => {
    renaming = pet;
    nameInput.value = nameOf(pet);
    showNameBox(true);
    nameInput.focus();
    nameInput.select();
  });
  nameInput.addEventListener("keydown", (e) => {
    if (e.key === "Enter" || e.key === "Escape") finishRename(e.key === "Enter");
  });
  nameInput.addEventListener("blur", () => finishRename(true));

  const grid = $("#grid");
  for (const animal of site.pets) {
    const card = document.createElement("button");
    card.type = "button";
    card.className = "card";
    card.dataset.slug = animal.slug;
    const picture = document.createElement("img");
    picture.src = `pets/${animal.slug}/thumb.webp`;
    picture.alt = "";
    picture.width = 176;
    picture.height = 140;
    picture.loading = "lazy";
    card.append(picture, nameOf(animal));
    card.addEventListener("click", () => {
      pet = animal;
      settings.pet = animal.slug;
      showStart = seconds();
      preload(pet);
      changed();
    });
    grid.append(card);
  }

  $$("#sizes .chip").forEach((chip) => chip.addEventListener("click", () => { settings.size = Number(chip.dataset.size); changed(); }));
  $("#tab-cats").addEventListener("click", () => { dogsTab = false; sync(); });
  $("#tab-dogs").addEventListener("click", () => { dogsTab = true; sync(); });
  $("#opt-sound").addEventListener("change", (e) => { settings.sound = e.target.checked; changed(); if (settings.sound) speak(); });
  $("#opt-pointer").addEventListener("change", (e) => { settings.pointer = e.target.checked; changed(); });
  $("#opt-typing").addEventListener("change", (e) => { settings.typing = e.target.checked; typing = false; changed(); });
  // The press that reached the button must not also count as a smack.
  $("#do-meow").addEventListener("click", () => { clicked = false; lastActivity = seconds(); setPose("meow"); if (settings.sound) speak(); });
  $("#do-roll").addEventListener("click", () => { clicked = false; lastActivity = seconds(); setPose("roll"); });
  $$("[data-pause]").forEach((button) => button.addEventListener("click", () => {
    paused = !paused;
    lastActivity = lastTick = seconds();
    sync();
  }));

  $$("[data-shot]").forEach((button) => button.addEventListener("click", () => {
    const picture = `img/manager-${button.dataset.shot}.png`;
    $("#shot").src = picture;
    $("#shot-link").href = picture;
    $$("[data-shot]").forEach((other) => mark(other, other === button));
  }));

  const full = $("#try-full");
  if (!document.documentElement.requestFullscreen) full.hidden = true;
  full.addEventListener("click", () => {
    if (document.fullscreenElement) document.exitFullscreen();
    else document.documentElement.requestFullscreen().catch(() => {});
  });
  document.addEventListener("fullscreenchange", () => {
    full.textContent = document.fullscreenElement ? "Leave full screen" : "Try full screen";
    sync();
  });

  // ---- Mouse, touch, wheel and keys. ----
  function follow(e) { mouse.x = e.clientX; mouse.y = e.clientY; }
  addEventListener("pointermove", follow, { passive: true });
  addEventListener("pointerdown", (e) => {
    follow(e);
    // A finger arrives from nowhere, so the pet walks over first and only smacks what it can reach.
    if (e.pointerType !== "touch" || Math.hypot(mouse.x - cat.x, mouse.y - cat.y) < 45 * settings.size) clicked = true;
  }, { passive: true });
  addEventListener("wheel", () => { rollUntil = seconds() + 0.9; lastActivity = seconds(); }, { passive: true });
  addEventListener("keydown", (e) => {
    const types = e.key.length === 1 || ["Backspace", "Enter", "Delete"].includes(e.key);
    const onControl = e.target.closest && e.target.closest("button, a, summary, input[type=checkbox]");
    if (!settings.typing || !types || onControl || e.ctrlKey || e.metaKey || e.altKey) return;
    typing = true;
    Object.assign(typingMouse, mouse);
    canvas.classList.add("faded");
  });
  addEventListener("pointermove", () => {
    if (typing && Math.abs(mouse.x - typingMouse.x) + Math.abs(mouse.y - typingMouse.y) > 25) {
      typing = false;
      canvas.classList.remove("faded");
    }
  }, { passive: true });

  if (matchMedia("(pointer: coarse)").matches) $("#hint").innerHTML = "<strong>It's already here.</strong> Tap anywhere and it comes to you.";
  if (paused) $("#hint").textContent = "Your system asks for less motion, so the pet is paused. Press Resume pet to let it follow you.";

  preload(pet);
  sync();
  requestAnimationFrame(tick);
})();
