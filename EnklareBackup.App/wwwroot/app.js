const $ = id => document.getElementById(id);
const send = msg => window.external.sendMessage(JSON.stringify(msg));
const fmtNum = n => n.toLocaleString("sv-SE");
const fmtBytes = b => {
  const mb = Math.round(b / 1e6);
  return `${b > 0 && mb === 0 ? "<1" : fmtNum(mb)} MB`;
};

function setLog(text) {
  $("log").textContent = text;
  $("log").hidden = !text;
}

function listText(paths, hidden) {
  return paths.join("\n") + (hidden > 0 ? `\n... och ${hidden} till (visar bara de första ${paths.length})` : "");
}

function clearOutput() {
  setLog("");
  $("previewLists").hidden = true;
}

function setBusy(busy) {
  for (const id of ["preview", "run", "addSources", "chooseDestination"]) {
    $(id).disabled = busy;
  }
  $("cancel").disabled = !busy;
}

function showStatus(text, isError) {
  $("status").textContent = text;
  $("status").className = isError ? "error" : "";
}

const sizes = {};
let lastSettings = null;
let lastPath = "";

function sizeText(source) {
  const size = sizes[source];
  if (!size) {
    return ["beräknar...", ""];
  }
  return size.missing ? ["saknas", ""] : [fmtBytes(size.bytes), `${fmtNum(size.files)} filer`];
}

function renderSettings(settings, path) {
  lastSettings = settings;
  lastPath = path;
  const list = $("sources");
  list.innerHTML = "";
  settings.sources.forEach((source, index) => {
    const li = document.createElement("li");
    const span = document.createElement("span");
    span.textContent = source;
    const [sizeLabel, filesLabel] = sizeText(source);
    const size = document.createElement("span");
    size.className = "size";
    size.textContent = sizeLabel;
    const files = document.createElement("span");
    files.className = "size";
    files.textContent = filesLabel;
    const button = document.createElement("button");
    button.textContent = "Ta bort";
    button.onclick = () => send({ cmd: "removeSource", index });
    li.append(span, size, files, button);
    list.append(li);
  });
  const known = settings.sources.map(source => sizes[source]);
  const allKnown = known.length > 0 && known.every(size => size);
  $("sourceTotalLabel").textContent = settings.sources.length > 0 ? "Totalt" : "";
  const totalBytes = known.reduce((sum, size) => sum + (size.bytes || 0), 0);
  const totalFiles = known.reduce((sum, size) => sum + (size.files || 0), 0);
  $("sourceTotal").textContent = settings.sources.length === 0 ? "" : allKnown ? fmtBytes(totalBytes) : "beräknar...";
  $("sourceTotalFiles").textContent = settings.sources.length > 0 && allKnown ? `${fmtNum(totalFiles)} filer` : "";
  $("destination").textContent = settings.destination || "(ej vald)";
}

function onMessage(msg) {
  switch (msg.type) {
    case "settings":
      for (const key of Object.keys(sizes)) {
        delete sizes[key];
      }
      renderSettings(msg.settings, msg.path);
      break;
    case "sourceSize":
      sizes[msg.path] = msg;
      if (lastSettings) {
        renderSettings(lastSettings, lastPath);
      }
      break;
    case "status":
      setBusy(true);
      showStatus(msg.text);
      break;
    case "preview":
      showStatus(`Förhandsgranskning: ${fmtNum(msg.copies)} att kopiera (${fmtBytes(msg.bytes)}), ${fmtNum(msg.deletes)} att radera, ${fmtNum(msg.skipped)} oförändrade.`);
      $("previewLists").hidden = false;
      $("copyTitle").textContent = `Kopieras (${fmtNum(msg.copies)})`;
      $("copyList").textContent = listText(msg.copyPaths, msg.hiddenCopies);
      $("deleteTitle").textContent = `Raderas (${fmtNum(msg.deletes)})`;
      $("deleteList").textContent = listText(msg.deletePaths, msg.hiddenDeletes);
      break;
    case "progress":
      $("progress").hidden = false;
      $("progress").max = msg.total;
      $("progress").value = msg.done;
      showStatus(`${fmtNum(msg.done)}/${fmtNum(msg.total)}  ${msg.current}`);
      break;
    case "done":
      $("progress").hidden = true;
      showStatus(`Klart på ${msg.seconds}s: ${fmtNum(msg.copied)} kopierade (${fmtBytes(msg.bytes)}), ${fmtNum(msg.deleted)} raderade, ${fmtNum(msg.skipped)} oförändrade, ${fmtNum(msg.errors.length)} fel.`, msg.errors.length > 0);
      setLog(msg.errors.map(e => `FEL  ${e.path}: ${e.message}`).join("\n"));
      break;
    case "cancelled":
      $("progress").hidden = true;
      showStatus("Avbruten.", true);
      break;
    case "error":
      $("progress").hidden = true;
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
send({ cmd: "load" });
