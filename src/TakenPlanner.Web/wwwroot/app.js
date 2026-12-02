"use strict";
(() => {
  const $ = (sel, root = document) => root.querySelector(sel);
  const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];
  const field = (root, name) => root.querySelector(`[data-field="${name}"]`);

  const ALL = "all";
  const WEEK = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
  const WEEK_NL = ["ma", "di", "wo", "do", "vr", "za", "zo"];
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
    const res = await fetch(url, {
      method,
      headers: { "Content-Type": "application/json", "X-TakenPlanner": "1" },
      body: body === undefined ? undefined : JSON.stringify(body),
      credentials: "same-origin",
    });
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
  const visibleProject = id => { const p = projectById(id); return p && (!p.archived || state.showArchived); };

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
    if (state.project !== ALL && !projectById(state.project)) state.project = ALL;
    render();
  }

  // ---------- render ----------
  function render() {
    renderProjects();
    renderTasks();
    renderCounts();
  }

  function projectCounts(pid) {
    const tasks = state.data.tasks.filter(t => pid === ALL ? visibleProject(t.projectId) : t.projectId === pid);
    return { open: tasks.filter(t => !t.closed).length, late: tasks.filter(t => t.status === "Overdue").length };
  }

  function renderProjects() {
    const list = $("#projectList"), sel = $("#projectSelect");
    list.replaceChildren(); sel.replaceChildren();
    const projects = [{ id: ALL, name: "★ Alle projecten", archived: false }]
      .concat(state.data.projects.filter(p => !p.archived || state.showArchived || p.id === state.project)
        .sort((a, b) => (a.archived - b.archived) || a.name.localeCompare(b.name, "nl")));
    for (const p of projects) {
      const c = projectCounts(p.id);
      const li = el("li", {
        class: [p.id === state.project ? "active" : "", p.archived ? "archived" : "", p.id === ALL ? "all" : ""].join(" "),
        tabindex: "0", role: "button",
        onclick: () => selectProject(p.id),
        onkeydown: e => { if (e.key === "Enter") selectProject(p.id); },
      },
        el("span", { class: "pname", title: p.name }, p.name + (p.archived ? " (archief)" : "")),
        el("span", { class: "pcount" }, c.open, c.late ? el("span", { class: "late", title: `${c.late} te laat` }, ` · ${c.late}!`) : null));
      list.append(li);
      sel.append(el("option", { value: p.id, selected: p.id === state.project }, `${p.name} (${c.open})`));
    }
    const cur = state.project === ALL ? null : projectById(state.project);
    $("#projectTitle").textContent = cur ? cur.name : "Alle projecten";
    $("#projectDesc").textContent = cur?.description || "";
    $("#projectDesc").hidden = !cur?.description;
    $("#projectActions").hidden = !cur;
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
      if (state.project === ALL ? !visibleProject(t.projectId) : t.projectId !== state.project) return false;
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
    $("#emptyMsg").textContent = state.data.projects.length === 0
      ? "Nog geen projecten. Maak eerst een project aan met ‘+ Nieuw’."
      : "Geen taken gevonden.";
    for (const t of tasks) {
      const tr = el("tr", { class: t.status, onclick: () => openDetail(t.id) },
        el("td", { class: "c-status" }, el("span", { class: "badge " + t.status }, STATUS_NL[t.status])),
        el("td", { class: "c-date" }, t.closed ? "—" : fmtShort(t.dueDate)),
        el("td", {}, el("div", { class: "task-title" }, t.title),
          el("div", { class: "task-sub mobile-only" }, `${projectById(t.projectId)?.name ?? ""} · ${userName(t.assignedUserId)} · ${t.recurrenceText}`),
          !t.closed && t.lastCompletedAt
            ? el("div", { class: "task-prev" }, `Vorige keer gereed: ${fmtShort(t.lastCompletedAt)} door ${t.lastCompletedBy}`)
            : null),
        el("td", { class: "col-project" }, projectById(t.projectId)?.name ?? ""),
        el("td", { class: "c-assigned" }, userName(t.assignedUserId)),
        el("td", { class: "c-rec" }, t.recurrenceText),
        el("td", { class: "act" }, t.closed ? null :
          el("button", { class: "complete-btn small", title: "Deze taak nu gereed melden", onclick: e => { e.stopPropagation(); openComplete(t.id); } }, "Gereed melden")));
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
  let editingProject = null;
  function openProject(p) {
    editingProject = p;
    const dlg = $("#projectDlg"), f = $("form", dlg);
    f.reset();
    $(".dlg-title", dlg).textContent = p ? "Project wijzigen" : "Nieuw project";
    $$(".edit-only", dlg).forEach(e => { e.hidden = !p; });
    if (p) {
      f.name.value = p.name; f.description.value = p.description; f.archived.checked = p.archived;
      field(dlg, "info").textContent = `Aangemaakt op ${fmtDateTime(p.createdAt)} door ${p.createdBy}.`;
    }
    openDialog(dlg);
    f.name.focus();
  }

  $("#projectDlg form").addEventListener("submit", async e => {
    e.preventDefault();
    const f = e.target;
    const body = { name: f.name.value, description: f.description.value, archived: f.archived.checked };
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
    if (!confirm(`Project ‘${p.name}’ verwijderen?\n\nDaarmee worden ook ${n} taak/taken en hun geschiedenis verwijderd.\nTip: u kunt een project ook archiveren.`)) return;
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
    if (!state.data.projects.some(p => !p.archived)) { toast("Maak eerst een project aan."); openProject(null); return; }
    editingTask = t;
    const f = taskForm;
    f.reset();
    $(".dlg-title", $("#taskDlg")).textContent = t ? "Taak wijzigen" : "Nieuwe taak";
    field(f, "dateLabel").textContent = t ? "Volgende datum" : "Eerste datum";
    f.projectId.replaceChildren(...state.data.projects.filter(p => !p.archived || p.id === t?.projectId)
      .map(p => el("option", { value: p.id }, p.name)));
    f.assignedUserId.replaceChildren(el("option", { value: "" }, "Iedereen"),
      ...state.data.users.map(u => el("option", { value: u.id }, u.displayName)));
    if (t) {
      f.title.value = t.title; f.description.value = t.description;
      f.projectId.value = t.projectId; f.assignedUserId.value = t.assignedUserId || "";
      f.dueDate.value = dateOnly(t.dueDate);
      const r = t.recurrence;
      f.type.value = r.type; f.interval.value = r.interval;
      $$("[name=day]", f).forEach(c => { c.checked = r.daysOfWeek.includes(c.value); });
      f.mode.value = r.mode;
      f.hasEnd.checked = !!r.endDate; f.endDate.value = r.endDate ? dateOnly(r.endDate) : "";
    } else {
      f.projectId.value = state.project !== ALL && !projectById(state.project)?.archived ? state.project : f.projectId.options[0].value;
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
    field(dlg, "project").textContent = projectById(t.projectId)?.name ?? "";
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
        el("div", {}, el("strong", {}, c.completedBy), ` meldde gereed op ${fmtDateTime(c.completedAt)}`),
        el("div", { class: "hint" }, `Gepland voor ${fmtLong(c.dueDate)}`),
        c.note ? el("div", { class: "note" }, c.note) : null))
        : [el("li", { class: "hint" }, "Nog niet gereedgemeld.")]));
    } catch (err) { hist.replaceChildren(el("li", { class: "error" }, err.message)); }
  }

  $("#detailDlg").addEventListener("click", async e => {
    const a = e.target.closest("[data-action]")?.dataset.action;
    const t = detailTask;
    if (!t || !a) return;
    if (a === "complete") { $("#detailDlg").close(); openComplete(t.id); }
    if (a === "edit") { $("#detailDlg").close(); openTask(t); }
    if (a === "delete") {
      if (!confirm(`Taak ‘${t.title}’ en de bijbehorende geschiedenis verwijderen?`)) return;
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
    field(dlg, "next").textContent = t.recurrence.type === "None"
      ? "Na gereedmelding is deze eenmalige taak afgerond."
      : "Na gereedmelding komt de taak automatisch terug op de volgende datum.";
    openDialog(dlg);
    f.note.focus();
  }

  $("#completeDlg form").addEventListener("submit", async e => {
    e.preventDefault();
    const f = e.target, t = completing;
    try {
      const r = await api("POST", `/api/tasks/${t.id}/complete`, { note: f.note.value, completedAt: f.completedAt.value });
      $("#completeDlg").close();
      await reload();
      toast(r.next ? `‘${t.title}’ is gereedgemeld. Komt terug op ${fmtLong(r.next)}.` : `‘${t.title}’ is gereedgemeld en afgerond.`);
    } catch (err) { showError(f, err); }
  });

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
  });

  $("#newProjectBtn").addEventListener("click", () => openProject(null));
  $("#editProjectBtn").addEventListener("click", () => openProject(projectById(state.project)));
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
