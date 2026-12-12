const $ = selector => document.querySelector(selector);
const repository = "https://github.com/intrepid-developer/aspire-hosting-railway";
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
const examples = await fetch("./examples.json").then(response => response.json()).catch(error => {
  $("#code").textContent = "Could not load examples.json.\nServe the site over HTTP and refresh.";
  throw error;
});
let example, service, selected, file = "source", content;
const svgNS = "http://www.w3.org/2000/svg";

function icon(kind) {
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
  const name = $("#example").value;
  example = examples[name];
  service = example.plan.services[0];
  const dependencies = example.plan.managedServices.filter(item =>
    Object.hasOwn(service.environment, "ConnectionStrings__" + item.name));
  if (service.volumeMountPath) {
    dependencies.push({ name: service.volumeMountPath, kind: "volume" });
  }
  $("#count").textContent = dependencies.length ? (dependencies.length + 1) + " resources" : "1 resource";
  const tree = document.createElement("div");
  tree.className = "tree";
  tree.append(node(service));
  if (dependencies.length) {
    const branches = document.createElement("div");
    branches.className = "branches";
    for (const dependency of dependencies) {
      const branch = document.createElement("div");
      branch.append(node(dependency));
      branches.append(branch);
    }
    tree.append(branches);
  }
  $("#canvas").replaceChildren(tree);
  const project = "samples/" + name + ".AppHost";
  $("#view").href = repository + "/tree/main/" + project;
  $("#command").title = "aspire publish --apphost " + project + "/" + name + ".AppHost.csproj";
  renderCode();
  selectResource(dependencies[0] ?? service);
}

function renderCode() {
  content = file === "source" ? example.source : JSON.stringify(example.plan, null, 2) + "\n";
  const code = $("#code");
  code.replaceChildren();
  for (const line of content.trimEnd().split("\n")) {
    const row = document.createElement("span");
    const pattern = /"([^"\\]|\\.)*"|\b(using|var|if|true|false|args)\b|\b\w+(?=\()/g;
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
  const pre = $("pre");
  pre.scrollLeft = 0;
  const blockHeight = rows[last].offsetTop + rows[last].offsetHeight - rows[first].offsetTop;
  const margin = Math.max(16, (pre.clientHeight - blockHeight) / 2);
  pre.scrollTop = Math.max(0, rows[first].offsetTop - margin);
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
$("#copy").addEventListener("click", () => copy(content, "File copied"));
$("#command").addEventListener("click", () => copy($("#command").title, "Publish command copied"));
$("#example").addEventListener("change", renderExample);
renderExample();
