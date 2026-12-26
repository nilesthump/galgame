"use strict";

const find = selector => document.querySelector(selector);
const all = selector => [...document.querySelectorAll(selector)];

// Keep the original cast text and track list in the HTML, including on file://.
const cast = all(".roster button");
function chooseMember(member) {
  for (const tab of cast) {
    const active = tab === member;
    tab.setAttribute("aria-selected", String(active));
    tab.tabIndex = active ? 0 : -1;
    document.getElementById(tab.getAttribute("aria-controls")).hidden = !active;
  }
}
cast.forEach((member, index) => {
  member.addEventListener("click", () => chooseMember(member));
  member.addEventListener("keydown", event => {
    const target = {
      ArrowLeft: (index - 1 + cast.length) % cast.length,
      ArrowRight: (index + 1) % cast.length,
      Home: 0,
      End: cast.length - 1
    }[event.key];
    if (target === undefined) return;
    event.preventDefault();
    chooseMember(cast[target]);
    cast[target].focus();
  });
});

const audio = find("audio");
const player = find(".player");
const tracks = all("[data-track]");
const problem = find("#problem");
function listen(track, toggle) {
  if (!track.hasAttribute("aria-current")) {
    audio.pause();
    for (const other of tracks) other.removeAttribute("aria-current");
    track.setAttribute("aria-current", "true");
    const id = track.dataset.track;
    const art = track.dataset.art || "still_" + id + "_1";
    audio.src = id === "loop" ? "assets/loop.ogg" : "assets/music/" + id + ".ogg";
    find("#album").src = "assets/art/" + art + ".webp";
    find("#now").textContent = track.querySelector("span").textContent;
  } else if (toggle && !audio.paused) {
    audio.pause();
    return;
  }
  problem.hidden = true;
  audio.play().catch(error => {
    // A quick change of tracks can cancel a pending play() request.
    if (error.name !== "AbortError") problem.hidden = false;
  });
}
tracks.forEach(track => track.addEventListener("click", () => listen(track, true)));
all("[data-theme]").forEach(link => {
  link.addEventListener("click", () => {
    listen(tracks.find(track => track.dataset.track === link.dataset.theme), false);
  });
});
audio.addEventListener("playing", () => player.classList.add("playing"));
audio.addEventListener("pause", () => player.classList.remove("playing"));
audio.addEventListener("error", () => {
  problem.hidden = false;
  player.classList.remove("playing");
});

const preview = find("#preview");
const lightbox = find("#lightbox");
const shots = all(".shots button");
let current = 0;
function showShot(index) {
  current = (index + shots.length) % shots.length;
  const shot = shots[current];
  const title = shot.querySelector("span").firstChild.textContent;
  const url = shot.querySelector("img").src;
  for (const button of shots) button.setAttribute("aria-pressed", String(button === shot));
  preview.href = url;
  preview.setAttribute("aria-label", "放大截图 · " + title);
  for (const image of all("#preview img, #lightbox img")) {
    image.src = url;
    image.alt = title;
  }
  lightbox.querySelector("b").textContent = (current + 1) + " / " + shots.length + "　" + title;
}
shots.forEach((shot, index) => shot.addEventListener("click", () => showShot(index)));
preview.addEventListener("click", event => {
  if (!lightbox.showModal) return;
  event.preventDefault();
  showShot(current);
  lightbox.showModal();
});
find(".previous").addEventListener("click", () => showShot(current - 1));
find(".next").addEventListener("click", () => showShot(current + 1));
lightbox.addEventListener("keydown", event => {
  if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") return;
  event.preventDefault();
  showShot(current + (event.key === "ArrowLeft" ? -1 : 1));
});

const cinema = find("#cinema");
const trailer = find("video");
all("[data-trailer]").forEach(link => {
  link.addEventListener("click", event => {
    if (!cinema.showModal) return;
    event.preventDefault();
    audio.pause();
    cinema.showModal();
    // Only the visitor's explicit play action starts playback.
    trailer.play().catch(() => { /* Keep the native controls and MP4 link available. */ });
  });
});
cinema.addEventListener("close", () => trailer.pause());

all("dialog").forEach(dialog => {
  dialog.querySelector(".close").addEventListener("click", () => dialog.close());
  dialog.addEventListener("click", event => {
    if (event.target === dialog) dialog.close();
  });
});
