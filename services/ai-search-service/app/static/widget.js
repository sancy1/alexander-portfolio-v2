/* AI Search widget — embeddable, no build step.
 * Usage:
 *   <script src="https://<host>/widget.js" data-api="https://<host>" data-mode="search|chat|both"></script>
 * Optional: data-theme, data-placeholder, data-position (bottom-right default).
 * Chat mode includes ChatGPT-style history: new chat, resume, rename, delete.
 */
(function () {
  "use strict";

  var script = document.currentScript;
  if (!script) return;
  var API = (script.getAttribute("data-api") || "").replace(/\/$/, "");
  var MODE = script.getAttribute("data-mode") || "both";
  var PLACEHOLDER = script.getAttribute("data-placeholder") || "Search or ask a question…";
  var POSITION = script.getAttribute("data-position") || "bottom-right";
  if (!API) { console.error("ai-search widget: data-api is required"); return; }

  var css = `
  .ais-root{position:fixed;${POSITION.includes("left")?"left":"right"}:24px;bottom:24px;z-index:99999;font-family:system-ui,-apple-system,sans-serif}
  .ais-btn{width:56px;height:56px;border-radius:50%;border:none;cursor:pointer;background:#2563eb;color:#fff;font-size:24px;box-shadow:0 4px 14px rgba(0,0,0,.25)}
  .ais-panel{display:none;position:absolute;bottom:68px;${POSITION.includes("left")?"left":"right"}:0;width:400px;max-width:calc(100vw - 48px);height:560px;max-height:calc(100vh - 120px);background:#fff;border-radius:14px;box-shadow:0 12px 40px rgba(0,0,0,.25);flex-direction:column;overflow:hidden}
  .ais-panel.open{display:flex}
  .ais-head{padding:10px 12px;border-bottom:1px solid #eee;display:flex;justify-content:space-between;align-items:center;gap:8px}
  .ais-head .t{font-weight:600;font-size:14px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;flex:1}
  .ais-icon{border:none;background:none;cursor:pointer;font-size:16px;padding:4px 6px;border-radius:6px}
  .ais-icon:hover{background:#f1f5f9}
  .ais-body{flex:1;overflow-y:auto;padding:12px}
  .ais-input{display:flex;gap:8px;padding:10px 12px;border-top:1px solid #eee}
  .ais-input input{flex:1;padding:9px 12px;border:1px solid #ddd;border-radius:8px;font-size:14px}
  .ais-input button{padding:9px 14px;border:none;border-radius:8px;background:#2563eb;color:#fff;cursor:pointer}
  .ais-msg{margin:8px 0;padding:10px 12px;border-radius:10px;max-width:92%;font-size:14px;line-height:1.5;white-space:pre-wrap}
  .ais-msg.user{background:#2563eb;color:#fff;margin-left:auto}
  .ais-msg.bot{background:#f1f5f9}
  .ais-src{font-size:12px;color:#64748b;margin-top:6px}
  .ais-src a{color:#2563eb;text-decoration:none}
  .ais-res{border:1px solid #e2e8f0;border-radius:8px;padding:8px 10px;margin:6px 0;font-size:13px}
  .ais-res a{color:#2563eb;text-decoration:none;font-weight:600}
  .ais-res .snip{color:#64748b;font-size:12px;margin-top:2px}
  .ais-typing{color:#94a3b8;font-style:italic}
  .ais-hist{position:absolute;top:0;left:0;bottom:0;width:260px;background:#f8fafc;border-right:1px solid #e2e8f0;display:none;flex-direction:column;z-index:2}
  .ais-hist.open{display:flex}
  .ais-hist .h-head{padding:10px;border-bottom:1px solid #eee;display:flex;justify-content:space-between;align-items:center}
  .ais-hist .h-head button{border:none;background:#2563eb;color:#fff;border-radius:6px;padding:5px 10px;font-size:12px;cursor:pointer}
  .ais-hist .h-list{flex:1;overflow-y:auto}
  .ais-hist .h-item{padding:9px 12px;font-size:13px;cursor:pointer;border-bottom:1px solid #f1f5f9;display:flex;justify-content:space-between;gap:6px;align-items:center}
  .ais-hist .h-item:hover{background:#eef2ff}
  .ais-hist .h-item.active{background:#dbeafe}
  .ais-hist .h-item .del{border:none;background:none;color:#94a3b8;cursor:pointer;font-size:13px}
  .ais-hist .h-item .del:hover{color:#dc2626}
  .ais-hist .h-empty{padding:16px;font-size:12px;color:#94a3b8;text-align:center}
  .ais-status{color:#94a3b8;font-size:12px;font-style:italic;padding:4px 0}
  .ais-card{border:1px solid #e2e8f0;border-radius:8px;padding:8px 10px;margin:6px 0;font-size:13px}
  .ais-card a{color:#2563eb;text-decoration:none;font-weight:600}
  .ais-card .snip{color:#64748b;font-size:12px;margin-top:2px}
  .ais-sugg{display:flex;flex-wrap:wrap;gap:6px;margin-top:8px}
  .ais-sugg button{border:1px solid #cbd5e1;background:#fff;border-radius:999px;padding:4px 10px;font-size:12px;cursor:pointer;color:#334155}
  .ais-sugg button:hover{background:#eef2ff}
  .ais-confirm{border:1px solid #f59e0b;background:#fffbeb;border-radius:10px;padding:10px 12px;margin:8px 0;font-size:13px}
  .ais-confirm .row{display:flex;gap:8px;margin-top:8px}
  .ais-confirm button{padding:6px 14px;border:none;border-radius:8px;font-size:12px;cursor:pointer}
  .ais-confirm .yes{background:#16a34a;color:#fff}
  .ais-confirm .no{background:#e2e8f0;color:#0f172a}
  .ais-fb{margin-top:6px;font-size:12px;color:#94a3b8}
  .ais-fb button{border:none;background:none;cursor:pointer;font-size:14px;padding:2px 4px}
  .ais-fb button:hover{transform:scale(1.2)}
  .ais-related{margin-top:12px;padding-top:12px;border-top:1px solid #e2e8f0}
  .ais-related h4{font-size:13px;font-weight:600;color:#334155;margin-bottom:8px}
  .ais-related .topic{display:inline-block;background:#f1f5f9;border-radius:999px;padding:4px 12px;margin:4px;font-size:12px;cursor:pointer;color:#2563eb}
  .ais-related .topic:hover{background:#dbeafe}
  .ais-media{margin-top:8px}
  .ais-media img{max-width:100%;border-radius:8px;margin:4px 0}
  .ais-media video{max-width:100%;border-radius:8px;margin:4px 0}
  .ais-meta{margin-top:8px;font-size:11px;color:#94a3b8;display:flex;gap:12px}
  .ais-meta span{display:flex;align-items:center;gap:4px}
  .ais-suggested{margin-top:12px;padding-top:12px;border-top:1px solid #e2e8f0}
  .ais-suggested h4{font-size:13px;font-weight:600;color:#334155;margin-bottom:8px}
  .ais-suggested .q{display:block;background:#fff;border:1px solid #e2e8f0;border-radius:8px;padding:8px 12px;margin:6px 0;font-size:13px;cursor:pointer;text-align:left;width:100%}
  .ais-suggested .q:hover{background:#f8fafc;border-color:#2563eb}`;

  var style = document.createElement("style");
  style.textContent = css;
  document.head.appendChild(style);

  var root = document.createElement("div");
  root.className = "ais-root";
  root.innerHTML = `
    <div class="ais-panel" id="aisPanel">
      <div class="ais-hist" id="aisHist">
        <div class="h-head"><b style="font-size:13px">Chats</b><button id="aisNew">+ New</button></div>
        <div class="h-list" id="aisHistList"></div>
      </div>
      <div class="ais-head">
        <button class="ais-icon" id="aisHistBtn" title="History">☰</button>
        <span class="t" id="aisTitle">New chat</span>
        <button class="ais-icon" id="aisClose" title="Close">✕</button>
      </div>
      <div class="ais-body" id="aisBody"></div>
      <div class="ais-input">
        <input id="aisInput" placeholder="${PLACEHOLDER}" maxlength="2000">
        <button id="aisSend">Send</button>
      </div>
    </div>
    <button class="ais-btn" id="aisOpen" title="Search">🔍</button>`;
  document.body.appendChild(root);

  var panel = root.querySelector(".ais-panel");
  var hist = root.querySelector(".ais-hist");
  var histList = root.querySelector("#aisHistList");
  var body = root.querySelector("#aisBody");
  var input = root.querySelector("#aisInput");
  var titleEl = root.querySelector("#aisTitle");
  var conversationId = null;
  var conversationTitle = "New chat";

  root.querySelector("#aisOpen").onclick = function () { panel.classList.add("open"); input.focus(); };
  root.querySelector("#aisClose").onclick = function () { panel.classList.remove("open"); };
  root.querySelector("#aisHistBtn").onclick = function () {
    hist.classList.toggle("open");
    if (hist.classList.contains("open")) loadHistory();
  };

  function api(path, opts) {
    opts = opts || {};
    opts.credentials = "include";
    opts.headers = Object.assign({ "Content-Type": "application/json" }, opts.headers || {});
    return fetch(API + path, opts).then(function (r) { return r.json(); });
  }

  function addMsg(cls, text) {
    var d = document.createElement("div");
    d.className = "ais-msg " + cls;
    d.textContent = text;
    body.appendChild(d);
    body.scrollTop = body.scrollHeight;
    return d;
  }

  function safeUrl(u) {
    try {
      var url = new URL(String(u || ""), window.location.href);
      return (url.protocol === "https:" || url.protocol === "http:") ? url.href : "";
    } catch (e) { return ""; }
  }

  function addSources(items) {
    if (!items || !items.length) return;
    var d = document.createElement("div");
    d.className = "ais-src";
    d.appendChild(document.createTextNode("Sources: "));
    items.forEach(function (s, i) {
      if (i > 0) d.appendChild(document.createTextNode(" · "));
      var href = safeUrl(s.url);
      if (!href) {
        d.appendChild(document.createTextNode(s.title || "untitled"));
        return;
      }
      var a = document.createElement("a");
      a.href = href;
      a.target = "_blank";
      a.rel = "noopener noreferrer";
      a.textContent = s.title || href;
      d.appendChild(a);
    });
    body.appendChild(d);
    body.scrollTop = body.scrollHeight;
  }

  function addCards(cards) {
    if (!cards || !cards.length) return;
    cards.forEach(function (c, idx) {
      var box = document.createElement("div");
      box.className = "ais-card";
      var href = safeUrl(c.url);
      var a = document.createElement("a");
      a.href = href || "#";
      a.target = "_blank";
      a.rel = "noopener noreferrer";
      a.textContent = c.title || "Untitled";
      if (href) a.onclick = function () { trackClick("", href, c.id, idx + 1); };
      if (!href) a.removeAttribute("href");
      box.appendChild(a);
      if (c.description) {
        var snip = document.createElement("div");
        snip.className = "snip";
        snip.textContent = c.description;
        box.appendChild(snip);
      }
      body.appendChild(box);
    });
    body.scrollTop = body.scrollHeight;
  }

  function addSuggestions(list) {
    if (!list || !list.length) return;
    var wrap = document.createElement("div");
    wrap.className = "ais-sugg";
    list.forEach(function (s) {
      var b = document.createElement("button");
      b.textContent = s;
      b.onclick = function () { input.value = s; send(); };
      wrap.appendChild(b);
    });
    body.appendChild(wrap);
    body.scrollTop = body.scrollHeight;
  }

  function addRelatedTopics(topics) {
    if (!topics || !topics.length) return;
    var wrap = document.createElement("div");
    wrap.className = "ais-related";
    var h = document.createElement("h4");
    h.textContent = "Related Topics";
    wrap.appendChild(h);
    topics.forEach(function (t) {
      var topic = document.createElement("span");
      topic.className = "topic";
      topic.textContent = t.related_query;
      // Store summary as data attribute for developers who want to show cards
      if (t.summary) {
        topic.setAttribute("data-summary", t.summary);
        topic.title = t.summary; // Tooltip on hover
      }
      topic.onclick = function () { input.value = t.related_query; send(); };
      wrap.appendChild(topic);
    });
    body.appendChild(wrap);
    body.scrollTop = body.scrollHeight;
  }

  function addMedia(mediaMap) {
    if (!mediaMap) return;
    var wrap = document.createElement("div");
    wrap.className = "ais-media";
    Object.keys(mediaMap).forEach(function (docId) {
      var media = mediaMap[docId];
      if (media.image_url) {
        var img = document.createElement("img");
        img.src = media.image_url;
        img.alt = "Related image";
        img.loading = "lazy";
        wrap.appendChild(img);
      }
      if (media.video_url) {
        var video = document.createElement("video");
        video.src = media.video_url;
        video.controls = true;
        video.preload = "metadata";
        wrap.appendChild(video);
      }
    });
    if (wrap.children.length > 0) {
      body.appendChild(wrap);
      body.scrollTop = body.scrollHeight;
    }
  }

  function addMetadata(meta) {
    if (!meta) return;
    var wrap = document.createElement("div");
    wrap.className = "ais-meta";
    if (meta.response_time_ms) {
      var time = document.createElement("span");
      time.textContent = "⏱ " + (meta.response_time_ms / 1000).toFixed(1) + "s";
      wrap.appendChild(time);
    }
    if (meta.confidence) {
      var conf = document.createElement("span");
      conf.textContent = "🎯 " + Math.round(meta.confidence * 100) + "%";
      wrap.appendChild(conf);
    }
    if (meta.sources_count) {
      var src = document.createElement("span");
      src.textContent = "📚 " + meta.sources_count + " sources";
      wrap.appendChild(src);
    }
    if (wrap.children.length > 0) {
      body.appendChild(wrap);
      body.scrollTop = body.scrollHeight;
    }
  }

  function addSuggestedQuestions(questions) {
    if (!questions || !questions.length) return;
    var wrap = document.createElement("div");
    wrap.className = "ais-suggested";
    var h = document.createElement("h4");
    h.textContent = "Suggested Questions";
    wrap.appendChild(h);
    questions.forEach(function (q) {
      var question = q.question || q;
      var btn = document.createElement("button");
      btn.className = "q";
      btn.textContent = question;
      btn.onclick = function () {
        input.value = question;
        send();
        // Record click
        api("/api/v1/learning/suggested-questions/click", {
          method: "POST",
          body: JSON.stringify({ question: question }),
        }).catch(function () {});
      };
      wrap.appendChild(btn);
    });
    body.appendChild(wrap);
    body.scrollTop = body.scrollHeight;
  }

  function addConfirmation(ev) {
    var box = document.createElement("div");
    box.className = "ais-confirm";
    var t = document.createElement("div");
    t.textContent = "Confirm action: " + (ev.capability || "action") +
      (ev.description ? " — " + ev.description : "");
    box.appendChild(t);
    var row = document.createElement("div");
    row.className = "row";
    var yes = document.createElement("button");
    yes.className = "yes"; yes.textContent = "Confirm";
    var no = document.createElement("button");
    no.className = "no"; no.textContent = "Cancel";
    function settle(label) {
      yes.disabled = no.disabled = true;
      t.textContent = label;
      row.remove();
    }
    yes.onclick = function () {
      fetch(API + "/api/v1/agent/actions/" + ev.action_id + "/confirm", {
        method: "POST", credentials: "include",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({}),
      }).then(function (r) { return r.json(); }).then(function (d) {
        settle(d && d.status === "executed" ? "Done." : "Action failed.");
      }).catch(function () { settle("Action failed."); });
    };
    no.onclick = function () {
      fetch(API + "/api/v1/agent/actions/" + ev.action_id + "/reject", {
        method: "POST", credentials: "include",
      }).then(function () { settle("Cancelled."); });
    };
    row.appendChild(yes); row.appendChild(no);
    box.appendChild(row);
    body.appendChild(box);
    body.scrollTop = body.scrollHeight;
  }

  function addFeedback(conversationId) {
    var wrap = document.createElement("div");
    wrap.className = "ais-fb";
    var up = document.createElement("button"); up.textContent = "👍"; up.title = "Helpful";
    var down = document.createElement("button"); down.textContent = "👎"; down.title = "Not helpful";
    var share = document.createElement("button"); share.textContent = "🔗"; share.title = "Share chat";
    var human = document.createElement("button"); human.textContent = "🧑"; human.title = "Talk to a human";
    function rate(r) {
      api("/api/v1/agent/feedback", {
        method: "POST",
        body: JSON.stringify({ rating: r, conversation_id: conversationId }),
      }).then(function () {
        wrap.textContent = r >= 4 ? "Thanks for the feedback!" : "Thanks — we'll improve.";
      }).catch(function () {});
    }
    up.onclick = function () { rate(5); };
    down.onclick = function () { rate(1); };
    share.onclick = function () {
      if (!conversationId) return;
      api("/api/v1/agent/conversations/" + conversationId + "/share", { method: "POST" })
        .then(function (d) {
          if (d && d.share_token) {
            var url = API + "/shared/" + d.share_token;
            if (navigator.clipboard) navigator.clipboard.writeText(url).catch(function () {});
            share.textContent = "✓";
          }
        }).catch(function () {});
    };
    human.onclick = function () {
      api("/api/v1/agent/handoff", {
        method: "POST",
        body: JSON.stringify({ conversation_id: conversationId }),
      }).then(function () {
        human.textContent = "✓";
        human.title = "Human agent notified";
      }).catch(function () {});
    };
    wrap.appendChild(up); wrap.appendChild(down);
    wrap.appendChild(share); wrap.appendChild(human);
    body.appendChild(wrap);
    body.scrollTop = body.scrollHeight;
  }

  function setTitle(t) { conversationTitle = t || "New chat"; titleEl.textContent = conversationTitle; }

  function newChat() {
    conversationId = null;
    setTitle("New chat");
    body.innerHTML = "";
    input.focus();
  }

  function loadHistory() {
    api("/api/v1/agent/conversations").then(function (data) {
      var items = (data && data.conversations) || [];
      if (!items.length) {
        histList.innerHTML = '<div class="h-empty">No chats yet</div>';
        return;
      }
      histList.innerHTML = "";
      items.forEach(function (c) {
        var div = document.createElement("div");
        div.className = "h-item" + (c.id === conversationId ? " active" : "");
        var label = document.createElement("span");
        label.textContent = c.title || "Untitled";
        label.style.cssText = "overflow:hidden;text-overflow:ellipsis;white-space:nowrap;flex:1";
        label.title = c.title || "Untitled";
        label.onclick = function () { openChat(c.id); };
        label.ondblclick = function () { renameChat(c.id, c.title || ""); };
        var del = document.createElement("button");
        del.className = "del";
        del.textContent = "✕";
        del.title = "Delete";
        del.onclick = function (e) { e.stopPropagation(); deleteChat(c.id); };
        div.appendChild(label);
        div.appendChild(del);
        histList.appendChild(div);
      });
    }).catch(function () { histList.innerHTML = '<div class="h-empty">History unavailable</div>'; });
  }

  function openChat(id) {
    api("/api/v1/agent/conversations/" + id).then(function (data) {
      if (!data || data.error) return;
      conversationId = data.conversation_id;
      setTitle(data.title || "Untitled");
      body.innerHTML = "";
      (data.messages || []).forEach(function (m) {
        addMsg(m.role === "user" ? "user" : "bot", m.content);
        if (m.sources && m.sources.length) addSources(m.sources);
      });
      hist.classList.remove("open");
    });
  }

  function renameChat(id, current) {
    var t = prompt("Rename chat:", current || "");
    if (!t || !t.trim()) return;
    api("/api/v1/agent/conversations/" + id, {
      method: "PATCH",
      body: JSON.stringify({ title: t.trim() }),
    }).then(function () { loadHistory(); if (id === conversationId) setTitle(t.trim()); });
  }

  function deleteChat(id) {
    if (!confirm("Delete this chat?")) return;
    fetch(API + "/api/v1/agent/conversations/" + id, {
      method: "DELETE", credentials: "include",
    }).then(function () {
      if (id === conversationId) newChat();
      loadHistory();
    });
  }

  root.querySelector("#aisNew").onclick = function () { newChat(); loadHistory(); };

  function trackClick(q, url, docId, rank) {
    fetch(API + "/api/v1/agent/click", {
      method: "POST", credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        query: q,
        document_id: docId || 0,
        rank: rank || 0,
        url: url,
      }),
    }).catch(function () {});
  }

  function doSearch(q) {
    fetch(API + "/api/v1/search/query", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ query: q, top_k: 5 }),
      credentials: "include",
    }).then(function (r) { return r.json(); }).then(function (data) {
      var d = document.createElement("div");
      d.className = "ais-msg bot";
      if (!data.results || !data.results.length) {
        d.textContent = "No results found.";
        if (data.suggestions && data.suggestions.length) {
          addSuggestions(data.suggestions.map(function (s) { return s.title || s; }));
        }
      } else {
        data.results.forEach(function (r, idx) {
          var box = document.createElement("div");
          box.className = "ais-res";
          var href = safeUrl(r.url);
          var a = document.createElement("a");
          a.href = href || "#";
          a.target = "_blank";
          a.rel = "noopener noreferrer";
          a.textContent = r.title || "Untitled";
          if (href) a.onclick = function () { trackClick(q, href, r.id, idx + 1); };
          if (!href) a.removeAttribute("href");
          box.appendChild(a);
          var snip = document.createElement("div");
          snip.className = "snip";
          snip.textContent = r.snippet || "";
          box.appendChild(snip);
          if (r.explanation) {
            var why = document.createElement("div");
            why.className = "snip";
            why.style.fontStyle = "italic";
            why.textContent = r.explanation;
            box.appendChild(why);
          }
          d.appendChild(box);
        });
      }
      body.appendChild(d);
      body.scrollTop = body.scrollHeight;
    }).catch(function () {
      addMsg("bot", "Search is unavailable right now.");
    });
  }

  function doChat(q) {
    var botMsg = addMsg("bot", "");
    botMsg.classList.add("ais-typing");
    botMsg.textContent = "…";
    fetch(API + "/api/v1/agent/chat", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        message: q,
        conversation_id: conversationId,
        page_url: window.location.href,
      }),
      credentials: "include",
    }).then(function (resp) {
      var reader = resp.body.getReader();
      var decoder = new TextDecoder();
      var buf = "";
      var acc = "";
      function pump() {
        return reader.read().then(function (chunk) {
          if (chunk.done) return;
          buf += decoder.decode(chunk.value, { stream: true });
          var parts = buf.split("\n\n");
          buf = parts.pop();
          parts.forEach(function (part) {
            var ev = (part.match(/event: (\w+)/) || [])[1];
            var dataLine = (part.match(/data: (.*)/) || [])[1];
            if (!dataLine) return;
            var data;
            try { data = JSON.parse(dataLine); } catch (e) { return; }
            if (ev === "start") {
              conversationId = data.conversation_id;
              if (conversationTitle === "New chat") setTitle(q.slice(0, 60));
            }
            if (ev === "status") {
              botMsg.classList.remove("ais-typing");
              botMsg.textContent = data.message || "…";
              botMsg.classList.add("ais-status");
            }
            if (ev === "delta") {
              botMsg.classList.remove("ais-typing", "ais-status");
              acc += data.text;
              botMsg.textContent = acc;
              body.scrollTop = body.scrollHeight;
            }
            if (ev === "cards") { addCards(data.cards); }
            if (ev === "sources") { addSources(data.sources || data.items); }
            if (ev === "suggestions") { addSuggestions(data.suggestions); }
            if (ev === "confirmation") { addConfirmation(data); }
            if (ev === "related_topics") { addRelatedTopics(data.topics); }
            if (ev === "media") { addMedia(data.media); }
            if (ev === "suggested_questions") { addSuggestedQuestions(data.questions); }
            if (ev === "metadata") { addMetadata(data); }
            if (ev === "done") {
              botMsg.classList.remove("ais-typing", "ais-status");
              if (acc) addFeedback(conversationId);
            }
            if (ev === "error") { botMsg.textContent = data.message || "Error"; }
          });
          return pump();
        });
      }
      return pump();
    }).catch(function () {
      botMsg.classList.remove("ais-typing");
      botMsg.textContent = "Chat is unavailable right now.";
    });
  }

  function send() {
    var q = input.value.trim();
    if (!q) return;
    input.value = "";
    addMsg("user", q);
    if (MODE === "search") doSearch(q);
    else doChat(q); // "chat" and "both" use the grounded chat endpoint
  }

  root.querySelector("#aisSend").onclick = send;
  input.addEventListener("keydown", function (e) { if (e.key === "Enter") send(); });
})();
