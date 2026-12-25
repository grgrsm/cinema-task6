const $ = (s) => document.querySelector(s),
  SIZE = 10;
const esc = (s) =>
  String(s ?? "").replace(/[&<>"']/g, (c) => `&#${c.charCodeAt(0)};`);
let data = [],
  page = 1,
  table = true,
  version = 0,
  busy = false,
  limit = 0,
  openId = null;
const modal = new bootstrap.Modal("#modal");
const trailerBox = (m) => `<div class="trailer" data-id="${m.id}"></div>`;
const social = (m) =>
  `<details class="mt-2"><summary>Likes and reviews</summary><span class="badge text-bg-primary">👍 ${m.likes}</span>${m.reviews.map((r) => `<blockquote class="mt-2">${esc(r.text)}<footer class="small text-secondary">${esc(r.author)}, ${esc(r.outlet)}</footer></blockquote>`).join("")}</details>`;
const extra = (m) =>
  `<p><b>Director:</b> ${esc(m.director)}<br>${m.runtime} min, ${esc(m.ageRating)}</p><p>${esc(m.synopsis)}</p>${social(m)}`;
function render() {
  Trailer.stop();
  $("#list").innerHTML = table
    ? `<div class="table-responsive"><table class="table align-middle"><thead><tr><th>#</th><th>Genre</th><th>Title</th><th>Cast</th><th>Year</th></tr></thead><tbody>${data.map((m) => `<tr role="button" tabindex="0" data-bs-toggle="collapse" data-bs-target="#r${m.id}"><td>${m.number}</td><td>${esc(m.genre)}</td><td>${esc(m.title)} ▾</td><td>${esc(m.cast.join(", "))}</td><td>${m.releaseYear}</td></tr><tr class="collapse" id="r${m.id}"><td colspan="5"><div class="row"><div class="col-md-6">${trailerBox(m)}</div><div class="col-md-6">${extra(m)}</div></div></td></tr>`).join("")}</tbody></table></div>`
    : `<div class="row g-3">${data.map((m) => `<div class="col-sm-6 col-lg-4"><div class="card h-100"><div class="card-body"><h2 class="h5">${m.number}. ${esc(m.title)}</h2><p class="small">${m.releaseYear}, ${esc(m.genre)}</p><p>${esc(m.cast.join(", "))}</p><button class="btn btn-sm btn-primary" data-open="${m.id}">Trailer and details</button></div></div></div>`).join("")}</div>`;
  const first = limit ? 1 : Math.max(1, page - 2),
    count = limit || 5;
  const button = (p, text, off) =>
    `<button class="btn btn-sm btn-${p === page && text === p ? "primary" : "outline-primary"}" data-page="${p}" ${off ? "disabled" : ""}>${text}</button>`;
  $("#pages").innerHTML = table
    ? button(page - 1, "Previous", page === 1) +
      Array.from({ length: count }, (_, i) =>
        button(first + i, first + i),
      ).join("") +
      button(page + 1, "Next", limit && page >= limit)
    : "";
}
function details() {
  const m = data.find((m) => m.id === openId);
  if (!m) return;
  $(".modal-title").textContent = m.title;
  $(".modal-body").innerHTML =
    `<div class="row g-4"><div class="col-md-7">${trailerBox(m)}</div><div class="col-md-5"><p>${m.releaseYear}, ${esc(m.genre)}<br>${esc(m.cast.join(", "))}</p>${extra(m)}</div></div>`;
  const box = $(".modal-body .trailer");
  Trailer.mount(box, m.id);
}
async function api(url, method = "GET") {
  const r = await fetch(url, { method }),
    body = await r.json().catch(() => ({}));
  if (!r.ok) throw new Error(body.error || "Request failed.");
  return body;
}
const polling = new Set();
async function poll(id) {
  if (polling.has(id)) return;
  polling.add(id);
  let t;
  do {
    await new Promise((r) => setTimeout(r, 6000));
    try {
      t = await api("/api/trailers/" + id);
      update(id, t);
    } catch {}
  } while (!t || t.status === "generating");
  polling.delete(id);
}
async function load(append) {
  if (append && (busy || (limit && page >= limit))) return;
  const v = ++version;
  busy = true;
  if (!append && !table) page = 1;
  const next = append ? page + 1 : page;
  const q = new URLSearchParams({
    lang: $("#lang").value,
    seed: $("#seed").value || 0,
    page: next,
    size: SIZE,
    likes: $("#likes").value,
    reviews: $("#reviews").value || 0,
  });
  try {
    const rows = await api("/api/movies?" + q);
    if (v !== version) return;
    data = append ? data.concat(rows) : rows;
    page = next;
    render();
  } catch (e) {
    if (v === version)
      $("#list").innerHTML =
        `<div class="alert alert-danger">${esc(e.message)}</div>`;
  }
  if (v === version) {
    busy = false;
    // observe again so a sentinel that is still visible loads the next batch
    if (!table) {
      observer.unobserve($("#more"));
      if (!$("#list .alert")) observer.observe($("#more"));
    }
  }
}
document.addEventListener("click", async (e) => {
  const d = e.target.closest("button")?.dataset;
  if (!d) return;
  if (d.page) {
    page = +d.page;
    load();
  }
  if (d.open) {
    openId = d.open;
    details();
    modal.show();
  }
});
document.addEventListener("shown.bs.collapse", (e) => {
  const box = e.target.querySelector(".trailer");
  if (!box.children.length) Trailer.mount(box, box.dataset.id);
});
document.addEventListener("hide.bs.collapse", () => Trailer.stop());
document.addEventListener("keydown", (e) => {
  if (e.key === "Enter" && e.target.matches("tr[data-bs-toggle]"))
    e.target.click();
});
const reset = () => {
  page = 1;
  scrollTo(0, 0);
  load();
};
["lang", "seed", "reviews"].forEach((i) =>
  $("#" + i).addEventListener("input", reset),
);
$("#likes").oninput = () => {
  $("#likesOut").textContent = $("#likes").value;
  reset();
};
$("#random").onclick = () => {
  $("#seed").value = crypto
    .getRandomValues(new BigUint64Array(1))[0]
    .toString();
  reset();
};
$("#view").onclick = () => {
  table = !table;
  $("#view").textContent = table ? "Gallery view" : "Table view";
  data = [];
  render();
  reset();
};
$("#modal").addEventListener("hidden.bs.modal", () => {
  Trailer.stop();
  openId = null;
  $(".modal-body").innerHTML = "";
});
const observer = new IntersectionObserver(
  ([e]) => {
    if (e.isIntersecting && !table && data.length) load(true);
  },
  { rootMargin: "300px" },
);
Promise.all([api("/api/locales"), api("/api/config")]).then(([l, c]) => {
  limit = c.pageLimit;
  $("#lang").innerHTML = l
    .map((x) => `<option value="${x.code}">${esc(x.name)}</option>`)
    .join("");
  load();
});
