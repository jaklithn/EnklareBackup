const $ = id => document.getElementById(id);
const send = msg => window.external.sendMessage(JSON.stringify(msg));
const fmtNum = n => n.toLocaleString("sv-SE");
const fmtBytes = b => {
  const mb = Math.round(b / 1e6);
  return `${b > 0 && mb === 0 ? "<1" : fmtNum(mb)} MB`;
};
const fmtGb = b => `${fmtNum(Math.round(b / 1e9))} GB`;
const baseName = p => p.split(/[\\/]/).filter(Boolean).pop() || p;
const folderIcon = '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/></svg>';

function setLog(text) {
  $("log").textContent = text;
  $("log").hidden = !text;
}

function setBusy(busy) {
  for (const id of ["preview", "run", "addSources", "chooseDestination"]) {
    $(id).disabled = busy;
  }
  $("cancel").disabled = !busy;
}

function showStatus(text, isError) {
  $("status").textContent = text;
  $("status").className = "status" + (isError ? " error" : "");
}

function setSummary(copies, bytes, deletes, skipped) {
  $("summary").innerHTML = "";
  const chips = [
    [`${fmtNum(copies)} filer att kopiera (${fmtBytes(bytes)})`, "chip add"],
    [`${fmtNum(deletes)} filer att radera`, "chip"],
    [`${fmtNum(skipped)} filer oförändrade`, "chip"]
  ];
  for (const [text, cls] of chips) {
    const chip = document.createElement("span");
    chip.className = cls;
    chip.textContent = text;
    $("summary").append(chip);
  }
}

function clearOutput() {
  setLog("");
  showStatus("");
  $("summary").innerHTML = "";
  $("previewLists").hidden = true;
  $("progress").classList.remove("show");
  $("pbar").style.width = "0%";
}

const lists = {
  copy: { files: [], hidden: 0, list: "copyList", empty: "copyEmpty", query: "qCopy", count: "copyCount", none: "Inga filer kopieras." },
  del: { files: [], hidden: 0, list: "delList", empty: "delEmpty", query: "qDel", count: "delCount", none: "Inga filer raderas från destinationen." }
};

function renderList(l) {
  const q = $(l.query).value.toLowerCase();
  const hits = l.files.filter(p => p.toLowerCase().includes(q));
  const list = $(l.list);
  list.innerHTML = "";
  for (const path of hits) {
    const li = document.createElement("li");
    li.textContent = path;
    li.title = path;
    list.append(li);
  }
  if (l.hidden > 0 && hits.length > 0 && !q) {
    const li = document.createElement("li");
    li.textContent = `… och ${fmtNum(l.hidden)} till (visar bara de första ${fmtNum(l.files.length)})`;
    list.append(li);
  }
  list.classList.toggle("hidden", hits.length === 0);
  $(l.empty).classList.toggle("hidden", hits.length > 0);
  $(l.empty).textContent = l.files.length === 0 ? l.none : "Inga filer matchar filtret.";
}

function setList(l, files, hidden, total) {
  l.files = files;
  l.hidden = hidden;
  $(l.count).textContent = fmtNum(total);
  renderList(l);
}

const sizes = {};
let lastSettings = null;

function sizeText(source) {
  const size = sizes[source];
  if (!size) {
    return ["beräknar...", ""];
  }
  return size.missing ? ["saknas", ""] : [fmtBytes(size.bytes), `${fmtNum(size.files)} filer`];
}

function renderSettings(settings) {
  lastSettings = settings;
  const list = $("sources");
  list.innerHTML = "";
  settings.sources.forEach((source, index) => {
    const [sizeLabel, filesLabel] = sizeText(source);
    const row = document.createElement("div");
    row.className = "row src";
    row.setAttribute("role", "row");

    const folder = document.createElement("div");
    folder.className = "folder";
    folder.innerHTML = `<div class="ico" aria-hidden="true">${folderIcon}</div><div class="meta"><div class="name"></div><div class="path"></div></div>`;
    folder.querySelector(".name").textContent = baseName(source);
    folder.querySelector(".path").textContent = source;
    folder.querySelector(".path").title = source;

    const size = document.createElement("span");
    size.className = "num";
    size.textContent = sizeLabel;
    const files = document.createElement("span");
    files.className = "num";
    files.textContent = filesLabel;

    const act = document.createElement("div");
    act.className = "act";
    const button = document.createElement("button");
    button.className = "btn small remove";
    button.textContent = "Ta bort";
    button.onclick = () => send({ cmd: "removeSource", index });
    act.append(button);

    row.append(folder, size, files, act);
    list.append(row);
  });

  const known = settings.sources.map(source => sizes[source]);
  const allKnown = known.length > 0 && known.every(size => size);
  $("sourceTotalLabel").textContent = settings.sources.length > 0 ? "Totalt" : "";
  const totalBytes = known.reduce((sum, size) => sum + (size?.bytes || 0), 0);
  const totalFiles = known.reduce((sum, size) => sum + (size?.files || 0), 0);
  $("sourceTotal").textContent = settings.sources.length === 0 ? "" : allKnown ? fmtBytes(totalBytes) : "beräknar...";
  $("sourceTotalFiles").textContent = settings.sources.length > 0 && allKnown ? `${fmtNum(totalFiles)} filer` : "";

  const dest = settings.destination;
  const volume = dest && dest.match(/^\/Volumes\/([^/]+)/);
  $("destName").textContent = dest ? (volume ? volume[1] : baseName(dest)) : "(ej vald)";
  $("destPath").textContent = dest || "";
}

function lastRunText(value) {
  const when = new Date(value.replace(" ", "T"));
  const startOfDay = d => new Date(d.getFullYear(), d.getMonth(), d.getDate());
  const days = Math.round((startOfDay(new Date()) - startOfDay(when)) / 86400000);
  const time = when.toLocaleTimeString("sv-SE", { hour: "2-digit", minute: "2-digit" });
  if (days === 0) {
    return `i dag ${time}`;
  }
  if (days === 1) {
    return `i går ${time}`;
  }
  return `${when.toLocaleDateString("sv-SE")} ${time}`;
}

function renderDestinationInfo(msg) {
  $("lastBox").hidden = !msg.lastRun;
  if (msg.lastRun) {
    $("lastText").textContent = `Senaste backup: ${lastRunText(msg.lastRun)}`;
  }

  const hasDisk = msg.totalBytes > 0;
  $("diskUsed").textContent = hasDisk ? fmtGb(msg.totalBytes - msg.freeBytes) : "";
  $("diskFree").textContent = hasDisk ? fmtGb(msg.freeBytes) : "";
  $("diskTotal").textContent = hasDisk ? fmtGb(msg.totalBytes) : "";
}

function onMessage(msg) {
  switch (msg.type) {
    case "settings":
      for (const key of Object.keys(sizes)) {
        delete sizes[key];
      }
      renderSettings(msg.settings);
      break;
    case "destinationInfo":
      renderDestinationInfo(msg);
      break;
    case "sourceSize":
      sizes[msg.path] = msg;
      if (lastSettings) {
        renderSettings(lastSettings);
      }
      break;
    case "status":
      setBusy(true);
      showStatus(msg.text);
      break;
    case "preview":
      showStatus("");
      setSummary(msg.copies, msg.bytes, msg.deletes, msg.skipped);
      $("previewLists").hidden = false;
      setList(lists.copy, msg.copyPaths, msg.hiddenCopies, msg.copies);
      setList(lists.del, msg.deletePaths, msg.hiddenDeletes, msg.deletes);
      break;
    case "progress":
      $("progress").classList.add("show");
      $("pbar").style.width = `${msg.done / msg.total * 100}%`;
      $("ptext").textContent = `${fmtNum(msg.done)} / ${fmtNum(msg.total)} · ${msg.current}`;
      showStatus("");
      break;
    case "done":
      $("progress").classList.remove("show");
      setSummary(msg.copied, msg.bytes, msg.deleted, msg.skipped);
      showStatus(`Klart på ${msg.seconds} s: ${fmtNum(msg.copied)} filer kopierade (${fmtBytes(msg.bytes)}), ${fmtNum(msg.deleted)} filer raderade, ${fmtNum(msg.errors.length)} fel.`, msg.errors.length > 0);
      setLog(msg.errors.map(e => `FEL  ${e.path}: ${e.message}`).join("\n"));
      break;
    case "cancelled":
      $("progress").classList.remove("show");
      showStatus("Avbruten.", true);
      break;
    case "error":
      $("progress").classList.remove("show");
      showStatus(msg.message, true);
      break;
    case "idle":
      setBusy(false);
      break;
  }
}

window.external.receiveMessage(raw => onMessage(JSON.parse(raw)));
$("addSources").onclick = () => send({ cmd: "addSources" });
$("chooseDestination").onclick = () => send({ cmd: "chooseDestination" });
$("preview").onclick = () => { clearOutput(); send({ cmd: "preview" }); };
$("run").onclick = () => { clearOutput(); send({ cmd: "run" }); };
$("cancel").onclick = () => send({ cmd: "cancel" });
$("qCopy").oninput = () => renderList(lists.copy);
$("qDel").oninput = () => renderList(lists.del);
send({ cmd: "load" });
