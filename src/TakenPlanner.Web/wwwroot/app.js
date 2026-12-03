"use strict";
(() => {
  const $ = (sel, root = document) => root.querySelector(sel);
  const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];
  const field = (root, name) => root.querySelector(`[data-field="${name}"]`);

  const ALL = "all";
  const WEEK = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
  const WEEK_NL = ["ma", "di", "wo", "do", "vr", "za", "zo"];
  const PALETTE = ["#0B6E99", "#D9730D", "#0F7B6C", "#AD1A72", "#6940A5", "#C4554D", "#2E7D32", "#B8860B", "#1565C0", "#5A6B7B"];
  const MONTHS_NL = ["jan", "feb", "mrt", "apr", "mei", "jun", "jul", "aug", "sep", "okt", "nov", "dec"];
  const STATUS_NL = { Overdue: "Open · te laat", Today: "Open · vandaag", Upcoming: "Open", Closed: "✔ Afgerond" };

  const state = {
    me: null, data: null,
    project: localGet("project") || ALL,
    filter: localGet("filter") || "open",
    onlyMine: localGet("onlyMine") === "1",
    showArchived: false, search: "",
  };

  function localGet(k) { try { return localStorage.getItem("tp." + k); } catch { return null; } }
  function localSet(k, v) { try { localStorage.setItem("tp." + k, v); } catch { /* geen opslag */ } }

  // ---------- helpers ----------
  async function api(method, url, body) {
    const headers = { "Content-Type": "application/json", "X-TakenPlanner": "1" };
    // PUT/DELETE worden door sommige servers (IIS/WebDAV), firewalls en proxy's geblokkeerd:
    // daarom altijd als POST versturen, met de bedoelde methode in een header.
    if (method !== "GET" && method !== "POST") { headers["X-HTTP-Method-Override"] = method; method = "POST"; }
    let res;
    try {
      res = await fetch(url, {
        method, headers,
        body: body === undefined ? undefined : JSON.stringify(body),
        credentials: "same-origin",
      });
    } catch {
      throw new Error("Geen verbinding met de server. Controleer de internetverbinding en probeer het opnieuw.");
    }
    if (res.status === 401 && url !== "/api/login") { showLogin(); throw new Error("Uw sessie is verlopen. Meld u opnieuw aan."); }
    let json = null;
    try { json = await res.json(); } catch { /* lege respons */ }
    if (!res.ok) throw new Error((json && json.error) || `Er ging iets mis (${res.status}).`);
    return json;
  }

  const dateOnly = s => (s || "").slice(0, 10);
  const toDate = s => { const [y, m, d] = dateOnly(s).split("-").map(Number); return new Date(y, m - 1, d); };
  const fmtLong = s => toDate(s).toLocaleDateString("nl-NL", { weekday: "long", day: "numeric", month: "long", year: "numeric" });
  const fmtShort = s => toDate(s).toLocaleDateString("nl-NL", { weekday: "short", day: "numeric", month: "short" });
  const fmtDateTime = s => new Date(s).toLocaleString("nl-NL", { day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit" });
  const localIsoNow = () => { const d = new Date(); d.setMinutes(d.getMinutes() - d.getTimezoneOffset()); return d.toISOString().slice(0, 16); };
  const fmtTime = m => (m === null || m === undefined) ? "" : `${Math.floor(m / 60)}:${String(m % 60).padStart(2, "0")}`;
  const addDays = (s, n) => { const d = toDate(s); d.setDate(d.getDate() + n); return d; };

  function el(tag, props = {}, ...children) {
    const e = document.createElement(tag);
    for (const [k, v] of Object.entries(props)) {
      if (k === "class") e.className = v;
      else if (k === "dataset") Object.assign(e.dataset, v);
      else if (k.startsWith("on")) e.addEventListener(k.slice(2), v);
      else if (v !== undefined && v !== null && v !== false) e.setAttribute(k, v === true ? "" : v);
    }
    for (const c of children.flat()) if (c !== null && c !== undefined) e.append(c instanceof Node ? c : document.createTextNode(String(c)));
    return e;
  }

  let toastTimer;
  function toast(msg) {
    const t = $("#toast");
    t.textContent = msg; t.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => { t.hidden = true; }, 4500);
  }

  function showError(form, err) {
    const p = $(".error", form);
    if (!p) return toast(err.message);
    p.textContent = err.message; p.hidden = false;
  }
  function clearError(form) { const p = $(".error", form); if (p) p.hidden = true; }

  const userName = id => id ? (state.data.users.find(u => u.id === id)?.displayName ?? "(onbekend)") : "Iedereen";
  const projectById = id => state.data.projects.find(p => p.id === id);
  const customerById = id => state.data.customers.find(c => c.id === id);
  const customerOfProject = p => p ? customerById(p.customerId) : undefined;
  const customerOfTask = t => customerOfProject(projectById(t.projectId));
  const colorOfTask = t => customerOfTask(t)?.color || PALETTE[PALETTE.length - 1];
  const visibleCustomer = c => c && (!c.archived || state.showArchived);
  const visibleProject = id => {
    const p = projectById(id);
    return p && (!p.archived || state.showArchived) && visibleCustomer(customerOfProject(p));
  };
  // Selectie in de zijbalk: ALL, "c:<klant-id>" of een project-id
  function inSelection(t, sel) {
    if (sel === ALL) return visibleProject(t.projectId);
    if (sel.startsWith("c:")) { const p = projectById(t.projectId); return !!p && p.customerId === sel.slice(2) && visibleProject(p.id); }
    return t.projectId === sel;
  }
  const selectionValid = sel => sel === ALL || (sel.startsWith("c:") ? !!customerById(sel.slice(2)) : !!projectById(sel));

  // ---------- views ----------
  function showView(id) {
    for (const v of ["loginView", "firstPwView", "appView"]) $("#" + v).hidden = v !== id;
  }

  function showLogin() {
    state.me = null; state.data = null;
    showView("loginView");
    $("#loginForm").reset();
    $("#loginForm [name=userName]").focus();
    for (const d of $$("dialog[open]")) d.close();
  }

  async function afterLogin(me) {
    state.me = me;
    if (me.mustChangePassword) {
      showView("firstPwView");
      $("#firstPwName").textContent = me.displayName;
      $("#firstPwForm").reset();
      $("#firstPwForm [name=new1]").focus();
      return;
    }
    showView("appView");
    $("#meName").textContent = me.displayName;
    $$(".admin-only").forEach(e => { e.hidden = !me.isAdmin; });
    await reload();
  }

  async function reload() {
    state.data = await api("GET", "/api/data");
    state.me = state.data.me;
    if (!selectionValid(state.project)) state.project = ALL;
    render();
  }

  // ---------- render ----------
  function render() {
    renderProjects();
    renderTasks();
    renderCounts();
  }

  function selectionCounts(sel) {
    const tasks = state.data.tasks.filter(t => inSelection(t, sel));
    return { open: tasks.filter(t => !t.closed).length, late: tasks.filter(t => t.status === "Overdue").length };
  }

  function countBadge(sel) {
    const c = selectionCounts(sel);
    return el("span", { class: "pcount" }, c.open, c.late ? el("span", { class: "late", title: `${c.late} te laat` }, ` · ${c.late}!`) : null);
  }

  function sideItem(sel, cls, label, title, extra) {
    return el("li", {
      class: cls + (sel === state.project ? " active" : ""), tabindex: "0", role: "button",
      onclick: () => selectProject(sel),
      onkeydown: e => { if (e.key === "Enter") selectProject(sel); },
    }, label, extra, countBadge(sel));
  }

  function renderProjects() {
    const list = $("#projectList"), sel = $("#projectSelect");
    list.replaceChildren(); sel.replaceChildren();
    list.append(sideItem(ALL, "all", el("span", { class: "pname" }, "★ Alles"), ""));
    sel.append(el("option", { value: ALL, selected: state.project === ALL }, `★ Alle klanten en projecten (${selectionCounts(ALL).open})`));

    const customers = state.data.customers
      .filter(c => visibleCustomer(c) || state.project === "c:" + c.id)
      .sort((a, b) => (a.archived - b.archived) || a.name.localeCompare(b.name, "nl"));
    for (const c of customers) {
      const csel = "c:" + c.id;
      const head = sideItem(csel, "customer" + (c.archived ? " archived" : ""),
        el("span", { class: "pname" }, el("span", { class: "swatch" }), c.name + (c.archived ? " (archief)" : "")),
        c.name,
        el("span", { class: "side-actions" },
          el("button", { class: "icon", title: `Project toevoegen voor ${c.name}`, "aria-label": "Project toevoegen",
            onclick: e => { e.stopPropagation(); openProject(null, c.id); } }, "+"),
          el("button", { class: "icon", title: `Klant ${c.name} wijzigen`, "aria-label": "Klant wijzigen",
            onclick: e => { e.stopPropagation(); openCustomer(c); } }, "✎")));
      head.style.setProperty("--c", c.color);
      list.append(head);
      const group = el("optgroup", { label: c.name });
      group.append(el("option", { value: csel, selected: state.project === csel }, `Alle projecten van ${c.name} (${selectionCounts(csel).open})`));

      const projects = state.data.projects
        .filter(p => p.customerId === c.id && (!p.archived || state.showArchived || p.id === state.project))
        .sort((a, b) => (a.archived - b.archived) || a.name.localeCompare(b.name, "nl"));
      for (const p of projects) {
        const li = sideItem(p.id, "project" + (p.archived ? " archived" : ""),
          el("span", { class: "pname", title: p.name }, p.name + (p.archived ? " (archief)" : "")), "");
        li.style.setProperty("--c", c.color);
        list.append(li);
        group.append(el("option", { value: p.id, selected: p.id === state.project }, `   ${p.name} (${selectionCounts(p.id).open})`));
      }
      if (projects.length === 0) {
        const li = el("li", { class: "project empty-project" },
          el("button", { class: "link small", onclick: () => openProject(null, c.id) }, "+ eerste project toevoegen"));
        li.style.setProperty("--c", c.color);
        list.append(li);
      }
      sel.append(group);
    }
    if (customers.length === 0)
      list.append(el("li", { class: "hint" }, "Nog geen klanten. Begin met ‘+ Klant’."));

    // kop boven de takenlijst
    const cust = state.project.startsWith("c:") ? customerById(state.project.slice(2)) : null;
    const proj = !cust && state.project !== ALL ? projectById(state.project) : null;
    const owner = cust || customerOfProject(proj);
    const chip = $("#customerChip");
    chip.hidden = !proj || !owner;
    if (owner) { chip.textContent = owner.name; chip.style.setProperty("--c", owner.color); }
    $("#projectTitle").replaceChildren(cust ? el("span", { class: "swatch big" }) : "", cust ? cust.name : proj ? proj.name : "Alle klanten en projecten");
    if (cust) $("#projectTitle").style.setProperty("--c", cust.color);
    const desc = cust ? cust.description : proj?.description;
    $("#projectDesc").textContent = desc || "";
    $("#projectDesc").hidden = !desc;
    $("#editProjectBtn").hidden = !proj;
    $("#editCustomerBtn").hidden = !cust;
    $("#addProjectBtn").hidden = !cust;
    $("#projectActions").hidden = !proj && !cust;
  }

  function selectProject(id) {
    state.project = id; localSet("project", id);
    render();
  }

  function filteredTasks() {
    const today = dateOnly(state.data.today);
    const week = addDays(today, 7);
    const q = state.search.trim().toLocaleLowerCase("nl");
    return state.data.tasks.filter(t => {
      if (!inSelection(t, state.project)) return false;
      if (state.onlyMine && t.assignedUserId && t.assignedUserId !== state.me.id) return false;
      switch (state.filter) {
        case "open": if (t.closed) return false; break;
        case "due": if (t.closed || dateOnly(t.dueDate) > today) return false; break;
        case "week": if (t.closed || toDate(t.dueDate) > week) return false; break;
        case "closed": if (!t.closed) return false; break;
      }
      if (q && !(t.title.toLocaleLowerCase("nl").includes(q) || t.description.toLocaleLowerCase("nl").includes(q))) return false;
      return true;
    });
  }

  function renderTasks() {
    const body = $("#taskBody");
    body.replaceChildren();
    const tasks = filteredTasks();
    $("#emptyMsg").hidden = tasks.length > 0;
    $("#emptyMsg").textContent = state.data.customers.length === 0
      ? "Nog geen klanten. Maak eerst een klant aan met ‘+ Klant’ en daarna een project."
      : state.data.projects.length === 0
        ? "Nog geen projecten. Voeg een project toe met de ‘+’ achter de klant."
        : "Geen taken gevonden.";
    for (const t of tasks) {
      const p = projectById(t.projectId), k = customerOfTask(t);
      const time = [t.estimatedMinutes != null ? `${fmtTime(t.estimatedMinutes)} geschat` : null,
                    t.workedTotalMinutes ? `${fmtTime(t.workedTotalMinutes)} gewerkt` : null].filter(Boolean);
      const tr = el("tr", { class: t.status, onclick: () => openDetail(t.id) },
        el("td", { class: "c-status" }, el("span", { class: "badge " + t.status }, STATUS_NL[t.status])),
        el("td", { class: "c-date" }, t.closed ? "—" : fmtShort(t.dueDate)),
        el("td", {}, el("div", { class: "task-title" }, t.title),
          el("div", { class: "task-sub mobile-only" }, `${k?.name ?? ""} · ${p?.name ?? ""} · ${userName(t.assignedUserId)} · ${t.recurrenceText}` + (time.length ? ` · ${time.join(", ")}` : "")),
          !t.closed && t.lastCompletedAt
            ? el("div", { class: "task-prev" }, `Vorige keer gereed: ${fmtShort(t.lastCompletedAt)} door ${t.lastCompletedBy}`)
            : null),
        el("td", { class: "col-project" }, el("div", { class: "cust-name" }, el("span", { class: "swatch" }), k?.name ?? ""), el("div", {}, p?.name ?? "")),
        el("td", { class: "c-assigned" }, userName(t.assignedUserId)),
        el("td", { class: "c-rec" }, t.recurrenceText),
        el("td", { class: "c-time" }, ...time.map(x => el("div", {}, x))),
        el("td", { class: "act" }, t.closed ? null :
          el("button", { class: "complete-btn small", title: "Deze taak nu gereed melden", onclick: e => { e.stopPropagation(); openComplete(t.id); } }, "Gereed melden")));
      tr.style.setProperty("--c", colorOfTask(t));
      body.append(tr);
    }
  }

  function renderCounts() {
    const mine = state.data.tasks.filter(t => visibleProject(t.projectId) && (!t.assignedUserId || t.assignedUserId === state.me.id));
    const late = mine.filter(t => t.status === "Overdue").length;
    const today = mine.filter(t => t.status === "Today").length;
    $("#counts").replaceChildren(
      el("span", { class: "cprefix" }, "Voor mij: "),
      el("span", { class: late ? "late" : "" }, `${late} te laat`), ` · ${today} vandaag`);
  }

  // ---------- dialogen: algemeen ----------
  function openDialog(dlg) {
    clearError(dlg);
    if (!dlg.open) dlg.showModal();
  }
  for (const dlg of $$("dialog")) {
    dlg.addEventListener("click", e => {
      const a = e.target.closest("[data-action=cancel],[data-action=close]");
      if (a) dlg.close();
    });
  }
  const anyDialogOpen = () => $$("dialog[open]").length > 0;

  // ---------- projecten ----------
  // ---------- klanten ----------
  let editingCustomer = null;
  const customerForm = $("#customerDlg form");
  const swatchBox = field(customerForm, "swatches");
  for (const color of PALETTE) {
    const b = el("button", { type: "button", class: "swatch-btn", title: color, "aria-label": `Kleur ${color}`,
      onclick: () => { customerForm.color.value = color.toLowerCase(); markSwatch(); } });
    b.style.setProperty("--c", color);
    b.dataset.color = color.toLowerCase();
    swatchBox.append(b);
  }
  function markSwatch() {
    for (const b of $$(".swatch-btn", swatchBox)) b.classList.toggle("selected", b.dataset.color === customerForm.color.value.toLowerCase());
    field(customerForm, "preview").style.setProperty("--c", customerForm.color.value);
  }
  customerForm.color.addEventListener("input", markSwatch);

  function nextColor() {
    const used = new Set(state.data.customers.map(c => c.color.toUpperCase()));
    return PALETTE.find(c => !used.has(c)) || PALETTE[state.data.customers.length % PALETTE.length];
  }

  function openCustomer(c) {
    editingCustomer = c;
    const dlg = $("#customerDlg"), f = customerForm;
    f.reset();
    $(".dlg-title", dlg).textContent = c ? "Klant wijzigen" : "Nieuwe klant";
    $$(".edit-only", dlg).forEach(e => { e.hidden = !c; });
    f.color.value = (c ? c.color : nextColor()).toLowerCase();
    if (c) {
      f.name.value = c.name; f.description.value = c.description; f.archived.checked = c.archived;
      const n = state.data.projects.filter(p => p.customerId === c.id).length;
      field(dlg, "info").textContent = n ? `${n} project(en) bij deze klant.` : "Nog geen projecten bij deze klant.";
    }
    markSwatch();
    openDialog(dlg);
    f.name.focus();
  }

  customerForm.addEventListener("submit", async e => {
    e.preventDefault();
    const f = customerForm;
    const body = { name: f.name.value, description: f.description.value, color: f.color.value, archived: f.archived.checked };
    try {
      if (editingCustomer) await api("PUT", `/api/customers/${editingCustomer.id}`, body);
      else {
        const r = await api("POST", "/api/customers", body);
        state.project = "c:" + r.id; localSet("project", state.project);
      }
      $("#customerDlg").close();
      await reload();
      if (!editingCustomer) toast("Klant aangemaakt. Voeg nu een project toe met ‘+ Project’.");
    } catch (err) { showError(f, err); }
  });

  $("#customerDlg [data-action=delete]").addEventListener("click", async () => {
    const c = editingCustomer;
    if (!confirm(`Klant ‘${c.name}’ verwijderen?`)) return;
    try {
      await api("DELETE", `/api/customers/${c.id}`);
      $("#customerDlg").close();
      selectProject(ALL);
      await reload();
    } catch (err) { showError(customerForm, err); }
  });

  // ---------- projecten ----------
  let editingProject = null;
  function openProject(p, customerId) {
    if (state.data.customers.length === 0) { toast("Maak eerst een klant aan."); openCustomer(null); return; }
    editingProject = p;
    const dlg = $("#projectDlg"), f = $("form", dlg);
    f.reset();
    $(".dlg-title", dlg).textContent = p ? "Project wijzigen" : "Nieuw project";
    $$(".edit-only", dlg).forEach(e => { e.hidden = !p; });
    f.customerId.replaceChildren(...state.data.customers
      .filter(c => !c.archived || c.id === p?.customerId || c.id === customerId)
      .sort((a, b) => a.name.localeCompare(b.name, "nl"))
      .map(c => el("option", { value: c.id }, c.name)));
    if (p) {
      f.name.value = p.name; f.description.value = p.description; f.archived.checked = p.archived;
      f.customerId.value = p.customerId;
      field(dlg, "info").textContent = `Aangemaakt op ${fmtDateTime(p.createdAt)} door ${p.createdBy}.`;
    } else {
      const cur = state.project.startsWith("c:") ? state.project.slice(2) : projectById(state.project)?.customerId;
      f.customerId.value = customerId || cur || f.customerId.options[0].value;
    }
    openDialog(dlg);
    f.name.focus();
  }

  $("#projectDlg form").addEventListener("submit", async e => {
    e.preventDefault();
    const f = e.target;
    const body = { customerId: f.customerId.value, name: f.name.value, description: f.description.value, archived: f.archived.checked };
    try {
      if (editingProject) await api("PUT", `/api/projects/${editingProject.id}`, body);
      else { const r = await api("POST", "/api/projects", body); selectProject(r.id); }
      $("#projectDlg").close();
      await reload();
    } catch (err) { showError(f, err); }
  });

  $("#projectDlg [data-action=delete]").addEventListener("click", async () => {
    const p = editingProject;
    const n = state.data.tasks.filter(t => t.projectId === p.id).length;
    if (!confirm(`Project ‘${p.name}’ verwijderen?\n\nDaarmee worden ook ${n} taak/taken verwijderd. De gewerkte uren blijven in het urenoverzicht staan.\nTip: u kunt een project ook archiveren.`)) return;
    try {
      await api("DELETE", `/api/projects/${p.id}`);
      $("#projectDlg").close();
      selectProject(ALL);
      await reload();
    } catch (err) { showError($("#projectDlg form"), err); }
  });

  // ---------- taken: formulier ----------
  let editingTask = null;
  const taskForm = $("#taskDlg form");
  const weekdaysBox = field(taskForm, "weekdays");
  WEEK.forEach((d, i) => weekdaysBox.append(
    el("label", {}, el("input", { type: "checkbox", name: "day", value: d }), el("span", {}, WEEK_NL[i]))));

  function openTask(t) {
    if (!state.data.projects.some(p => !p.archived)) { toast("Maak eerst een klant en een project aan."); openProject(null); return; }
    editingTask = t;
    const f = taskForm;
    f.reset();
    $(".dlg-title", $("#taskDlg")).textContent = t ? "Taak wijzigen" : "Nieuwe taak";
    field(f, "dateLabel").textContent = t ? "Volgende datum" : "Eerste datum";
    f.projectId.replaceChildren(...state.data.customers
      .slice().sort((a, b) => a.name.localeCompare(b.name, "nl"))
      .map(c => {
        const ps = state.data.projects.filter(p => p.customerId === c.id && ((!p.archived && !c.archived) || p.id === t?.projectId));
        return ps.length ? el("optgroup", { label: c.name }, ...ps.map(p => el("option", { value: p.id }, p.name))) : null;
      }).filter(Boolean));
    f.assignedUserId.replaceChildren(el("option", { value: "" }, "Iedereen"),
      ...state.data.users.map(u => el("option", { value: u.id }, u.displayName)));
    if (t) {
      f.title.value = t.title; f.description.value = t.description;
      f.projectId.value = t.projectId; f.assignedUserId.value = t.assignedUserId || "";
      f.dueDate.value = dateOnly(t.dueDate);
      f.estimated.value = fmtTime(t.estimatedMinutes);
      const r = t.recurrence;
      f.type.value = r.type; f.interval.value = r.interval;
      $$("[name=day]", f).forEach(c => { c.checked = r.daysOfWeek.includes(c.value); });
      f.mode.value = r.mode;
      f.hasEnd.checked = !!r.endDate; f.endDate.value = r.endDate ? dateOnly(r.endDate) : "";
    } else {
      const firstOfCustomer = state.project.startsWith("c:")
        ? state.data.projects.find(p => p.customerId === state.project.slice(2) && !p.archived)?.id : null;
      f.projectId.value = projectById(state.project) && !projectById(state.project).archived ? state.project
        : firstOfCustomer || f.projectId.options[0].value;
      f.assignedUserId.value = state.me.id;
      f.dueDate.value = dateOnly(state.data.today);
      f.type.value = "None";
    }
    updateTaskForm();
    openDialog($("#taskDlg"));
    f.title.focus();
  }

  function recurrenceFromForm() {
    const f = taskForm;
    return {
      type: f.type.value,
      interval: Math.max(1, parseInt(f.interval.value, 10) || 1),
      daysOfWeek: f.type.value === "Weekly" ? $$("[name=day]:checked", f).map(c => c.value) : [],
      mode: f.mode.value,
      anchorDay: 0,
      endDate: f.type.value !== "None" && f.hasEnd.checked && f.endDate.value ? f.endDate.value : null,
    };
  }

  let previewTimer, previewSeq = 0;
  function updateTaskForm() {
    const f = taskForm, type = f.type.value, n = parseInt(f.interval.value, 10) || 1;
    $(".recurring", f).hidden = type === "None";
    $(".weekly-only", f).hidden = type !== "Weekly";
    f.endDate.disabled = !f.hasEnd.checked;
    if (f.hasEnd.checked && !f.endDate.value && f.dueDate.value) {
      const d = toDate(f.dueDate.value); d.setFullYear(d.getFullYear() + 1);
      f.endDate.value = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
    }
    field(f, "unit").textContent = { Daily: n === 1 ? "dag" : "dagen", Weekly: n === 1 ? "week" : "weken", Monthly: n === 1 ? "maand" : "maanden", Yearly: "jaar" }[type] || "";
    clearTimeout(previewTimer);
    previewTimer = setTimeout(async () => {
      const out = field(f, "preview");
      if (!f.dueDate.value) { out.textContent = ""; return; }
      const seq = ++previewSeq;
      try {
        const r = await api("POST", "/api/recurrence/preview", { start: f.dueDate.value, recurrence: recurrenceFromForm(), count: type === "None" ? 1 : 5 });
        if (seq !== previewSeq) return;
        const list = r.dates.map(fmtShort).join(", ");
        out.textContent = type === "None" ? `Eenmalige taak op ${fmtLong(r.dates[0])}.`
          : `${r.text}.\nVolgende keren: ${list}${r.dates.length === 5 ? ", …" : "."}` +
            (f.mode.value === "AfterCompletion" ? "\n(De werkelijke datums hangen af van wanneer de taak gereed wordt gemeld.)" : "");
      } catch { /* voorbeeld is niet essentieel */ }
    }, 150);
  }
  taskForm.addEventListener("input", updateTaskForm);
  taskForm.addEventListener("change", updateTaskForm);

  taskForm.addEventListener("submit", async e => {
    e.preventDefault();
    const f = taskForm;
    const body = {
      projectId: f.projectId.value, title: f.title.value, description: f.description.value,
      assignedUserId: f.assignedUserId.value || null, dueDate: f.dueDate.value, recurrence: recurrenceFromForm(),
      estimated: f.estimated.value,
    };
    if (editingTask?.closed && !confirm("Deze taak is afgerond. Door op te slaan wordt de taak weer geopend. Doorgaan?")) return;
    try {
      if (editingTask) await api("PUT", `/api/tasks/${editingTask.id}`, body);
      else await api("POST", "/api/tasks", body);
      $("#taskDlg").close();
      await reload();
      toast(editingTask ? "Taak opgeslagen." : "Taak aangemaakt.");
    } catch (err) { showError(f, err); }
  });

  // ---------- taken: details ----------
  let detailTask = null;
  async function openDetail(id) {
    const t = state.data.tasks.find(x => x.id === id);
    if (!t) return;
    detailTask = t;
    const dlg = $("#detailDlg");
    field(dlg, "title").textContent = t.title;
    const b = field(dlg, "badge"); b.className = "badge " + t.status; b.textContent = STATUS_NL[t.status];
    field(dlg, "description").textContent = t.description;
    const k = customerOfTask(t);
    const kEl = field(dlg, "customer");
    kEl.replaceChildren(el("span", { class: "swatch" }), k?.name ?? "");
    if (k) kEl.style.setProperty("--c", k.color);
    field(dlg, "project").textContent = projectById(t.projectId)?.name ?? "";
    field(dlg, "estimated").textContent = t.estimatedMinutes != null ? `${fmtTime(t.estimatedMinutes)} per keer` : "niet ingevuld";
    field(dlg, "worked").textContent = t.workedTotalMinutes ? `${fmtTime(t.workedTotalMinutes)} in totaal` : "nog niets geregistreerd";
    field(dlg, "assigned").textContent = userName(t.assignedUserId);
    field(dlg, "due").textContent = t.closed ? "—" : fmtLong(t.dueDate);
    field(dlg, "state").textContent = t.closed
      ? "Afgerond"
      : t.lastCompletedAt
        ? `Open — vorige keer gereed gemeld op ${fmtDateTime(t.lastCompletedAt)} door ${t.lastCompletedBy}`
        : "Open — nog niet gereed gemeld";
    field(dlg, "recurrence").textContent = t.recurrenceText;
    $("[data-action=complete]", dlg).hidden = t.closed;
    const hist = field(dlg, "history");
    hist.replaceChildren(el("li", { class: "hint" }, "Laden…"));
    openDialog(dlg);
    try {
      const h = await api("GET", `/api/tasks/${id}/history`);
      $("[data-action=undo]", dlg).hidden = h.length === 0;
      hist.replaceChildren(...(h.length ? h.map(c => el("li", {},
        el("div", { class: "hist-head" },
          el("span", {}, el("strong", {}, c.completedBy), ` meldde gereed op ${fmtDateTime(c.completedAt)}`),
          el("span", { class: "hist-time" },
            c.workedMinutes != null ? `${fmtTime(c.workedMinutes)} gewerkt` : "geen tijd",
            " ",
            el("button", { class: "link small", onclick: () => editWorked(c) }, "wijzig"))),
        el("div", { class: "hint" }, `Gepland voor ${fmtLong(c.dueDate)}`),
        c.note ? el("div", { class: "note" }, c.note) : null))
        : [el("li", { class: "hint" }, "Nog niet gereedgemeld.")]));
    } catch (err) { hist.replaceChildren(el("li", { class: "error" }, err.message)); }
  }

  async function editWorked(c) {
    const v = prompt(`Gewerkte tijd voor de gereedmelding van ${fmtDateTime(c.completedAt)} (bijv. 1:30 of 1,5):`, fmtTime(c.workedMinutes));
    if (v === null) return;
    try {
      await api("PUT", `/api/completions/${c.id}/worked`, { worked: v });
      await reload();
      openDetail(c.taskId);
      toast("Gewerkte tijd aangepast.");
    } catch (err) { toast(err.message); }
  }

  $("#detailDlg").addEventListener("click", async e => {
    const a = e.target.closest("[data-action]")?.dataset.action;
    const t = detailTask;
    if (!t || !a) return;
    if (a === "complete") { $("#detailDlg").close(); openComplete(t.id); }
    if (a === "edit") { $("#detailDlg").close(); openTask(t); }
    if (a === "delete") {
      if (!confirm(`Taak ‘${t.title}’ verwijderen?\n\nDe gewerkte uren blijven in het urenoverzicht staan.`)) return;
      try { await api("DELETE", `/api/tasks/${t.id}`); $("#detailDlg").close(); await reload(); toast("Taak verwijderd."); }
      catch (err) { toast(err.message); }
    }
    if (a === "undo") {
      if (!confirm(`De laatste gereedmelding van ‘${t.title}’ terugdraaien?`)) return;
      try { await api("POST", `/api/tasks/${t.id}/undo`); await reload(); openDetail(t.id); toast("Gereedmelding teruggedraaid."); }
      catch (err) { toast(err.message); }
    }
  });

  // ---------- gereed melden ----------
  let completing = null;
  function openComplete(id) {
    const t = state.data.tasks.find(x => x.id === id);
    if (!t || t.closed) return;
    completing = t;
    const dlg = $("#completeDlg"), f = $("form", dlg);
    f.reset();
    field(dlg, "title").textContent = t.title;
    field(dlg, "info").textContent = `Gepland voor ${fmtLong(t.dueDate)} · ${userName(t.assignedUserId)} · ${t.recurrenceText}`;
    f.completedAt.value = localIsoNow();
    f.completedAt.max = localIsoNow();
    f.worked.value = fmtTime(t.estimatedMinutes);
    field(dlg, "estimate").textContent = t.estimatedMinutes != null
      ? `Geschat: ${fmtTime(t.estimatedMinutes)}. Pas aan naar de werkelijk gewerkte tijd.`
      : "Bijvoorbeeld 1:30, 1,5 of 45m. Mag leeg blijven.";
    field(dlg, "next").textContent = t.recurrence.type === "None"
      ? "Na gereedmelding is deze eenmalige taak afgerond."
      : "Na gereedmelding komt de taak automatisch terug op de volgende datum.";
    openDialog(dlg);
    f.worked.focus();
    f.worked.select();
  }

  $("#completeDlg form").addEventListener("submit", async e => {
    e.preventDefault();
    const f = e.target, t = completing;
    try {
      const r = await api("POST", `/api/tasks/${t.id}/complete`, { note: f.note.value, completedAt: f.completedAt.value, worked: f.worked.value });
      $("#completeDlg").close();
      await reload();
      toast(r.next ? `‘${t.title}’ is gereedgemeld. Komt terug op ${fmtLong(r.next)}.` : `‘${t.title}’ is gereedgemeld en afgerond.`);
    } catch (err) { showError(f, err); }
  });

  // ---------- urenoverzicht ----------
  const reportDlg = $("#reportDlg");
  const reportMonth = $("[name=month]", reportDlg), reportCustomer = $("[name=customer]", reportDlg);

  function openReport() {
    if (!reportMonth.value) reportMonth.value = dateOnly(state.data.today).slice(0, 7);
    const keep = reportCustomer.value;
    reportCustomer.replaceChildren(el("option", { value: "" }, "Alle klanten"),
      ...state.data.customers.slice().sort((a, b) => a.name.localeCompare(b.name, "nl")).map(c => el("option", { value: c.id }, c.name)));
    reportCustomer.value = keep && customerById(keep) ? keep
      : state.project.startsWith("c:") ? state.project.slice(2) : "";
    openDialog(reportDlg);
    loadReport();
  }

  let reportSeq = 0;
  async function loadReport() {
    const month = reportMonth.value;
    if (!/^\d{4}-\d{2}$/.test(month)) return;
    const q = `month=${month}` + (reportCustomer.value ? `&customer=${reportCustomer.value}` : "");
    field(reportDlg, "csv").setAttribute("href", `/api/report.csv?${q}`);
    const seq = ++reportSeq;
    let r;
    try { r = await api("GET", `/api/report?${q}`); } catch (err) { showError(reportDlg, err); return; }
    if (seq !== reportSeq) return;
    clearError(reportDlg);
    const [y, m] = month.split("-").map(Number);
    const monthName = new Date(y, m - 1, 1).toLocaleDateString("nl-NL", { month: "long", year: "numeric" });

    // jaar: staafjes per maand
    field(reportDlg, "year").textContent = y;
    const max = Math.max(60, ...r.months.map(x => x.workedMinutes));
    field(reportDlg, "months").replaceChildren(...r.months.map(x => {
      const bar = el("span", { class: "bar" });
      bar.style.height = `${Math.round(100 * x.workedMinutes / max)}%`;
      return el("button", {
        class: "month" + (x.month === m ? " active" : ""), title: `${MONTHS_NL[x.month - 1]} ${y}: ${fmtTime(x.workedMinutes)} gewerkt, ${x.count} keer gereed`,
        onclick: () => { reportMonth.value = `${y}-${String(x.month).padStart(2, "0")}`; loadReport(); },
      }, el("span", { class: "bar-wrap" }, bar), el("span", { class: "m-hours" }, x.workedMinutes ? fmtTime(x.workedMinutes) : "–"),
         el("span", { class: "m-name" }, MONTHS_NL[x.month - 1]));
    }));

    // totalen van de maand
    const worked = r.rows.reduce((a, x) => a + (x.workedMinutes || 0), 0);
    const est = r.rows.reduce((a, x) => a + (x.estimatedMinutes || 0), 0);
    field(reportDlg, "monthName").textContent = monthName;
    field(reportDlg, "totals").replaceChildren(
      el("div", { class: "stat" }, el("span", { class: "stat-v" }, fmtTime(worked) || "0:00"), el("span", { class: "stat-l" }, "uur gewerkt")),
      el("div", { class: "stat" }, el("span", { class: "stat-v" }, fmtTime(est) || "0:00"), el("span", { class: "stat-l" }, "uur geschat")),
      el("div", { class: "stat" }, el("span", { class: "stat-v" }, r.rows.length), el("span", { class: "stat-l" }, "keer gereed gemeld")));

    // per klant en project
    const groups = new Map();
    for (const x of r.rows) {
      if (!groups.has(x.customerId)) groups.set(x.customerId, { name: x.customer, color: x.color, worked: 0, est: 0, n: 0, projects: new Map() });
      const g = groups.get(x.customerId);
      g.worked += x.workedMinutes || 0; g.est += x.estimatedMinutes || 0; g.n++;
      if (!g.projects.has(x.projectId)) g.projects.set(x.projectId, { name: x.project, worked: 0, est: 0, n: 0 });
      const p = g.projects.get(x.projectId);
      p.worked += x.workedMinutes || 0; p.est += x.estimatedMinutes || 0; p.n++;
    }
    const gBody = field(reportDlg, "groups");
    gBody.replaceChildren();
    for (const g of [...groups.values()].sort((a, b) => b.worked - a.worked)) {
      const tr = el("tr", { class: "g-cust" }, el("td", {}, el("span", { class: "swatch" }), g.name),
        el("td", { class: "num" }, g.n), el("td", { class: "num" }, fmtTime(g.est)), el("td", { class: "num strong" }, fmtTime(g.worked)));
      tr.style.setProperty("--c", g.color);
      gBody.append(tr);
      for (const p of [...g.projects.values()].sort((a, b) => b.worked - a.worked)) {
        const pr = el("tr", { class: "g-proj" }, el("td", {}, p.name),
          el("td", { class: "num" }, p.n), el("td", { class: "num" }, fmtTime(p.est)), el("td", { class: "num" }, fmtTime(p.worked)));
        pr.style.setProperty("--c", g.color);
        gBody.append(pr);
      }
    }

    // alle gereedmeldingen
    field(reportDlg, "rows").replaceChildren(...r.rows.map(x => {
      const tr = el("tr", {},
        el("td", {}, new Date(x.completedAt).toLocaleDateString("nl-NL", { weekday: "short", day: "numeric", month: "short" })),
        el("td", {}, el("span", { class: "swatch" }), x.customer), el("td", {}, x.project), el("td", {}, x.task),
        el("td", {}, x.completedBy), el("td", { class: "num" }, fmtTime(x.estimatedMinutes)), el("td", { class: "num strong" }, fmtTime(x.workedMinutes)));
      tr.style.setProperty("--c", x.color);
      return tr;
    }));
    field(reportDlg, "empty").hidden = r.rows.length > 0;
    $(".report-detail", reportDlg).hidden = r.rows.length === 0;
  }
  reportMonth.addEventListener("change", loadReport);
  reportCustomer.addEventListener("change", loadReport);

  // ---------- wachtwoord ----------
  async function changePassword(f, needOld) {
    clearError(f);
    if (f.new1.value !== f.new2.value) throw new Error("De nieuwe wachtwoorden zijn niet gelijk.");
    return api("POST", "/api/password", { oldPassword: needOld ? f.old.value : null, newPassword: f.new1.value });
  }

  $("#firstPwForm").addEventListener("submit", async e => {
    e.preventDefault();
    try { const me = await changePassword(e.target, false); toast("Wachtwoord opgeslagen."); await afterLogin(me); }
    catch (err) { showError(e.target, err); }
  });

  $("#pwDlg form").addEventListener("submit", async e => {
    e.preventDefault();
    try { await changePassword(e.target, true); $("#pwDlg").close(); toast("Uw wachtwoord is gewijzigd."); }
    catch (err) { showError(e.target, err); }
  });

  // ---------- gebruikersbeheer ----------
  async function openUsers() {
    const dlg = $("#usersDlg");
    openDialog(dlg);
    try {
      const users = await api("GET", "/api/admin/users");
      field(dlg, "rows").replaceChildren(...users.map(u => {
        const un = el("input", { type: "text", value: u.userName, "aria-label": "Inlognaam" });
        const dn = el("input", { type: "text", value: u.displayName, "aria-label": "Naam" });
        const ad = el("input", { type: "checkbox", checked: u.isAdmin, "aria-label": "Beheerder" });
        return el("tr", {},
          el("td", {}, un), el("td", {}, dn), el("td", {}, ad),
          el("td", { class: "hint" }, u.mustChangePassword ? "Moet wachtwoord kiezen" : "Actief"),
          el("td", {},
            el("button", { class: "small primary", onclick: async () => {
              try { await api("PUT", `/api/admin/users/${u.id}`, { userName: un.value, displayName: dn.value, isAdmin: ad.checked }); toast("Gebruiker opgeslagen."); await reload(); await openUsers(); }
              catch (err) { showError(dlg, err); }
            } }, "Opslaan"), " ",
            el("button", { class: "small", onclick: async () => {
              if (!confirm(`Wachtwoord van ${u.displayName} resetten naar ‘welkom’?`)) return;
              try { await api("POST", `/api/admin/users/${u.id}/reset`); toast(`Wachtwoord van ${u.displayName} is gereset naar ‘welkom’.`); await openUsers(); }
              catch (err) { showError(dlg, err); }
            } }, "Reset wachtwoord")));
      }));
    } catch (err) { showError(dlg, err); }
  }

  // ---------- events ----------
  $("#loginForm").addEventListener("submit", async e => {
    e.preventDefault();
    const f = e.target, errEl = $("#loginError");
    errEl.hidden = true;
    try { await afterLogin(await api("POST", "/api/login", { userName: f.userName.value, password: f.password.value })); }
    catch (err) { errEl.textContent = err.message; errEl.hidden = false; f.password.select(); }
  });

  async function logout() {
    try { await api("POST", "/api/logout"); } catch { /* toch afmelden */ }
    showLogin();
  }

  const menu = $("#menu"), menuBtn = $("#menuBtn");
  menuBtn.addEventListener("click", e => { e.stopPropagation(); menu.hidden = !menu.hidden; menuBtn.setAttribute("aria-expanded", String(!menu.hidden)); });
  document.addEventListener("click", () => { menu.hidden = true; menuBtn.setAttribute("aria-expanded", "false"); });
  document.addEventListener("click", e => {
    const a = e.target.closest("[data-action]")?.dataset.action;
    if (a === "logout") logout();
    if (a === "password") { $("#pwDlg form").reset(); openDialog($("#pwDlg")); }
    if (a === "users") openUsers();
    if (a === "report") openReport();
  });

  $("#newCustomerBtn").addEventListener("click", () => openCustomer(null));
  $("#newCustomerBtnM").addEventListener("click", () => openCustomer(null));
  $("#editProjectBtn").addEventListener("click", () => openProject(projectById(state.project)));
  $("#editCustomerBtn").addEventListener("click", () => openCustomer(customerById(state.project.slice(2))));
  $("#addProjectBtn").addEventListener("click", () => openProject(null, state.project.slice(2)));
  $("#reportBtn").addEventListener("click", openReport);
  $("#newTaskBtn").addEventListener("click", () => openTask(null));
  $("#projectSelect").addEventListener("change", e => selectProject(e.target.value));
  $("#showArchived").addEventListener("change", e => { state.showArchived = e.target.checked; render(); });
  const filterSel = $("#filter"); filterSel.value = state.filter;
  filterSel.addEventListener("change", e => { state.filter = e.target.value; localSet("filter", state.filter); renderTasks(); });
  const mineBox = $("#onlyMine"); mineBox.checked = state.onlyMine;
  mineBox.addEventListener("change", e => { state.onlyMine = e.target.checked; localSet("onlyMine", state.onlyMine ? "1" : "0"); renderTasks(); });
  $("#search").addEventListener("input", e => { state.search = e.target.value; renderTasks(); });

  // Wijzigingen van andere gebruikers ophalen
  async function autoRefresh() {
    if (!state.me || state.me.mustChangePassword || anyDialogOpen() || document.hidden) return;
    try { await reload(); } catch { /* volgende keer opnieuw */ }
  }
  setInterval(autoRefresh, 30000);
  document.addEventListener("visibilitychange", autoRefresh);

  // ---------- start ----------
  (async () => {
    try { await afterLogin(await api("GET", "/api/me")); }
    catch { showLogin(); }
  })();
})();
