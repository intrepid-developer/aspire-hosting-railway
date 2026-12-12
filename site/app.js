const $ = selector => document.querySelector(selector);
const types = {
  github: ["GitHub build", "serviceInstanceDeployV2", "M7 8v9a5 5 0 0 0 10 0V8M7 8a3 3 0 1 0 0-6 3 3 0 1 0 0 6M17 8a3 3 0 1 0 0-6 3 3 0 1 0 0 6M17 16q10 0 10-8M27 8a3 3 0 1 0 0-6 3 3 0 1 0 0 6"],
  function: ["Bun Function", "serviceInstanceUpdate", "M8 6 2 12l6 6M24 6l6 6-6 6M11 10h10M11 22q4 0 5-10t6-10"],
  volume: ["Persistent volume", "volumeCreate", "M3 14 7 3h18l4 11M3 14h26v8H3ZM22 18h2M7 18h7"],
  api: ["Container image", "serviceInstanceDeployV2", "M3 19h26M6 19V5h20v14M9 11l3-3m-3 3 3 3m11-3-3-3m3 3-3 3m-3-7-2 8M1 21h30"],
  website: ["Railway Website", "serviceCreate", "M3 3h26v19H3ZM3 9h26M7 6h.5M11 6h.5M8 14h6M8 18h13"],
  postgres: ["PostgreSQL template", "templateDeployV2", "M5 5a11 4 0 1 0 22 0 11 4 0 1 0-22 0v14a11 4 0 0 0 22 0V5M5 12a11 4 0 0 0 22 0"],
  mysql: ["MySQL template", "templateDeployV2"],
  mongo: ["MongoDB template", "templateDeployV2", "M16 1C6 8 7 17 16 22c9-5 10-14 0-21ZM16 11v13"],
  redis: ["Redis template", "templateDeployV2", "M2 7 16 1l14 6-14 6ZM7 10l-5 2 14 6 14-6-5-2M7 15l-5 2 14 6 14-6-5-2"],
  bucket: ["Object storage bucket", "bucketCreate", "M5 5a11 4 0 1 0 22 0 11 4 0 1 0-22 0l3 15a8 3 0 0 0 16 0l3-15"]
};
let examples;
let example, service, selected, file = "source", content;
const svgNS = "http://www.w3.org/2000/svg";

function icon(kind) {
  if (kind === "api" || kind === "github") {
    const badge = document.createElement("b");
    badge.className = "dotnet";
    badge.textContent = ".NET";
    return badge;
  }
  const svg = document.createElementNS(svgNS, "svg");
  svg.setAttribute("viewBox", "0 0 32 25");
  svg.setAttribute("aria-hidden", "true");
  svg.classList.add(kind);
  const path = document.createElementNS(svgNS, "path");
  path.setAttribute("d", types[kind][2] ?? types.postgres[2]);
  svg.append(path);
  return svg;
}

function kindOf(item) {
  if (item.kind) return item.kind;
  if (item.functionSourcePath) return "function";
  if (item.gitHubRepository) return "github";
  return item.websiteRepository ? "website" : "api";
}

function selectResource(item) {
  selected = item;
  for (const node of document.querySelectorAll(".node")) {
    node.setAttribute("aria-pressed", node.value === item.name);
  }
  const kind = kindOf(item);
  $("#resource").replaceChildren(icon(kind), item.name);
  $("#kind").textContent = types[kind][0];
  $("#operation").textContent = types[kind][1];
  $("#binding").textContent = {
    website: "GitHub · " + item.rootDirectory,
    github: "Branch · " + item.branch,
    function: item.functionSourcePath,
    volume: "Mount · " + service.volumeMountPath,
    api: item.image
  }[kind] ?? "ConnectionStrings__" + item.name;
  highlightResource();
}

function node(item) {
  const button = document.createElement("button");
  button.className = "node";
  button.value = item.name;
  button.append(icon(kindOf(item)), item.name);
  button.addEventListener("click", () => selectResource(item));
  return button;
}

function renderExample() {
  const name = location.hash.slice(1);
  const active = Object.hasOwn(examples, name) ? name : "Playground";
  for (const button of document.querySelectorAll("#choices button")) {
    button.setAttribute("aria-pressed", button.value === active);
  }
  example = examples[active];
  service = example.plan.services[0];
  const dependencies = example.plan.managedServices.filter(item =>
    Object.hasOwn(service.environment, "ConnectionStrings__" + item.name));
  if (service.volumeMountPath) {
    dependencies.push({ name: service.volumeMountPath, kind: "volume" });
  }
  const tree = document.createElement("div");
  tree.className = "tree";
  tree.append(node(service));
  if (dependencies.length) {
    const branches = document.createElement("div");
    branches.className = "branches";
    const connectors = document.createElementNS(svgNS, "svg");
    connectors.setAttribute("viewBox", "0 0 100 100");
    connectors.setAttribute("preserveAspectRatio", "none");
    connectors.setAttribute("aria-hidden", "true");
    for (const [i, dependency] of dependencies.entries()) {
      const path = document.createElementNS(svgNS, "path");
      const end = 100 * (i + .5) / dependencies.length;
      path.setAttribute("d", "M0 50H25C65 50 35 " + end + " 75 " + end + "H100");
      connectors.append(path);
      const branch = document.createElement("div");
      branch.append(node(dependency));
      branches.append(branch);
    }
    tree.append(connectors, branches);
  }
  $("#canvas").replaceChildren(tree);
  const project = "samples/" + active + ".AppHost";
  $("#view").href = "examples.html#" + active.toLowerCase();
  $("#command").title = "aspire publish --apphost " + project + "/" + active + ".AppHost.csproj";
  renderCode();
  selectResource(dependencies[0] ?? service);
  if (file === "source") $(".editor pre").scrollTop = 0;
  if (Object.hasOwn(examples, name)) $(".explorer").scrollIntoView();
}

function renderCode() {
  content = file === "source" ? example.source : JSON.stringify(example.plan, null, 2) + "\n";
  formatCode($("#code"), content);
}

function formatCode(code, text) {
  code.replaceChildren();
  for (const line of text.trimEnd().split("\n")) {
    const row = document.createElement("span");
    const pattern = /"([^"\\]|\\.)*"|\b(using|var|if|true|false|args|aspire|dotnet|git|curl|irm)\b|\b\w+(?=\()|\b[A-Z]\w*/g;
    let start = 0;
    for (const match of line.matchAll(pattern)) {
      const token = document.createElement("span");
      token.textContent = match[0];
      token.className = match[0][0] === '"' ? (line[match.index + match[0].length] === ":" ? "method" : "literal")
        : match[2] ? "keyword" : "method";
      row.append(line.slice(start, match.index), token);
      start = match.index + match[0].length;
    }
    row.append(line.slice(start));
    code.append(row);
  }
}

function highlightResource() {
  const rows = [...$("#code").children];
  const lines = rows.map(row => row.textContent);
  const name = JSON.stringify(selected.name);
  let first, last;
  if (selected.kind === "volume") {
    first = last = lines.findIndex(line => line.includes(name) &&
      line.includes(file === "source" ? ".WithVolume(" : '"volumeMountPath"'));
  } else if (file === "source") {
    first = lines.findIndex(line => line.includes(".Add") && line.includes("(" + name));
    // Stop at the end of the fluent statement, including any configuration
    // lambda. Semicolons inside its body belong to the same resource.
    let braces = 0;
    last = lines.findIndex((line, i) => {
      if (i < first) return false;
      for (const char of line.replace(/"[^"]*"/g, "")) {
        if (char === "{") braces++;
        if (char === "}") braces--;
      }
      return braces === 0 && line.endsWith(";");
    });
  } else {
    first = lines.findIndex(line => line.includes('"name": ' + name)) - 1;
    last = first + JSON.stringify(selected, null, 2).split("\n").length - 1;
  }
  if (first < 0 || last < first) {
    throw new Error("Cannot locate " + selected.name + " in " + file);
  }
  rows.forEach((row, i) => row.classList.toggle("selected", i >= first && i <= last));
  const pre = $(".editor pre");
  pre.scrollLeft = 0;
  const blockHeight = rows[last].offsetTop + rows[last].offsetHeight - rows[first].offsetTop;
  const margin = Math.max(16, (pre.clientHeight - blockHeight) / 2);
  pre.scrollTop = Math.max(0, rows[first].offsetTop - margin);
}

async function setupExamples() {
  try {
    examples = await fetch("./examples.json").then(response => response.json());
  } catch {
    $("#code").textContent = "Could not load examples. Refresh to try again.";
    return;
  }
  for (const tab of ["source", "plan"]) {
    $("#" + tab).addEventListener("click", () => {
      $("#" + file).setAttribute("aria-pressed", "false");
      file = tab;
      $("#" + file).setAttribute("aria-pressed", "true");
      renderCode();
      highlightResource();
    });
  }
  for (const button of document.querySelectorAll("#choices button")) {
    button.addEventListener("click", () => location.hash = button.value);
  }
  $("#copy").addEventListener("click", () => copy(content, "File copied"));
  $("#command").addEventListener("click", () => copy($("#command").title, "Publish command copied"));
  const large = $("#large");
  const pane = $(".graph-pane");
  const zoom = $("#zoom");
  zoom.addEventListener("click", () => {
    if (large.open) return large.close();
    large.append(pane);
    zoom.setAttribute("aria-label", "Close graph");
    zoom.querySelector("use").setAttribute("href", "#close");
    large.showModal();
  });
  large.addEventListener("close", () => {
    $(".tools").before(pane);
    zoom.setAttribute("aria-label", "Expand graph");
    zoom.querySelector("use").setAttribute("href", "#expand");
    zoom.focus({ preventScroll: true });
    highlightResource();
  });
  window.addEventListener("hashchange", renderExample);
  renderExample();
}

let hideMessage;
async function copy(text, confirmation) {
  const message = $("output");
  try {
    await navigator.clipboard.writeText(text);
    message.textContent = confirmation;
  } catch {
    window.prompt("Copy this text", text);
    return;
  }
  clearTimeout(hideMessage);
  hideMessage = setTimeout(() => message.textContent = "", 2000);
}

function setupGuide() {
  const small = matchMedia("(max-width: 860px)");
  const sidebar = $(".sidebar");
  const resize = () => sidebar.open = !small.matches;
  small.addEventListener("change", resize);
  resize();

  for (const pre of document.querySelectorAll("article pre")) {
    const code = pre.querySelector("code");
    const text = code.textContent;
    const language = code.className.replace("language-", "");
    const bar = document.createElement("div");
    bar.className = "bar";
    bar.textContent = { sh: "Shell", bash: "Bash", csharp: "C#", powershell: "PowerShell" }[language]
      ?? (language.toUpperCase() || "Text");
    const button = document.createElement("button");
    button.setAttribute("aria-label", "Copy code");
    button.innerHTML = '<svg><use href="#duplicate"/></svg>';
    button.addEventListener("click", () => copy(text.trimEnd(), "Code copied"));
    bar.append(button);
    pre.before(bar);
    pre.tabIndex = 0;
    formatCode(code, text);
  }

  const headings = [...document.querySelectorAll("article h2")];
  const links = [...document.querySelectorAll(".toc a")];
  function trackSection() {
    const last = window.innerHeight + window.scrollY >= document.documentElement.scrollHeight - 1;
    const active = last ? headings.length - 1 : Math.max(0,
      headings.findLastIndex(h => h.getBoundingClientRect().top <= 124));
    links.forEach((link, i) => {
      if (i === active) link.setAttribute("aria-current", "location");
      else link.removeAttribute("aria-current");
    });
  }
  window.addEventListener("scroll", trackSection, { passive: true });
  trackSection();
}

const dialog = $("#lookup");
const input = $("#lookup input");
const results = $("#results");
let index;
function search() {
  if (!index) return;
  const words = input.value.toLowerCase().trim().split(/\s+/);
  results.replaceChildren();
  const matches = index.map(item => {
    const heading = item.title.toLowerCase();
    const body = (item.page + item.text).toLowerCase();
    const score = words.reduce((sum, word) => sum +
      (heading.includes(word) ? 3 : body.includes(word) ? 1 : -Infinity), 0);
    return { ...item, score };
  }).filter(item => item.score > 0 && (words[0] || item.page === item.title));
  matches.sort((a, b) => b.score - a.score || (words[0] ? a.title.length - b.title.length : 0));
  for (const item of matches.slice(0, 25)) {
    const link = document.createElement("a");
    link.href = item.url;
    link.textContent = item.title;
    if (item.title !== item.page) {
      const label = document.createElement("small");
      label.textContent = item.page;
      link.append(label);
    }
    link.addEventListener("click", () => dialog.close());
    results.append(link);
  }
  results.scrollTop = 0;
  if (!matches.length) results.textContent = "No matches. Try a resource name or a command.";
}

async function openSearch() {
  dialog.showModal();
  input.focus();
  input.select();
  if (!index) {
    results.textContent = "Loading documentation…";
    try {
      index = await fetch("./search.json").then(response => response.json());
    } catch {
      results.textContent = "Search is unavailable. Close and reopen to retry.";
      return;
    }
  }
  search();
}

dialog.addEventListener("keydown", event => {
  if (event.key === "Enter" && event.target === input) results.firstElementChild?.click();
  if (event.key !== "ArrowDown" && event.key !== "ArrowUp") return;
  event.preventDefault();
  const links = [input, ...results.children];
  const i = links.indexOf(document.activeElement);
  links[(i + (event.key === "ArrowDown" ? 1 : -1) + links.length) % links.length].focus();
});
input.addEventListener("input", search);
$("#lookup button").addEventListener("click", () => dialog.close());
$("#find").addEventListener("click", openSearch);
if (!/Mac|iPhone|iPad/.test(navigator.platform)) $("kbd").textContent = "Ctrl K";
const menu = $("#toggle");
menu.addEventListener("click", () => menu.setAttribute("aria-expanded", menu.getAttribute("aria-expanded") !== "true"));
document.addEventListener("keydown", event => {
  if (event.key === "Escape") menu.setAttribute("aria-expanded", "false");
  if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === "k" && !$("dialog[open]")) {
    event.preventDefault();
    openSearch();
  }
});

if ($(".workspace")) setupExamples();
else setupGuide();
