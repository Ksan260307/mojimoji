// もじもじ牧場：ブラウザの機能（マイク・読み上げ・保存の同期・ページの出来事）を Unity から使う
mergeInto(LibraryManager.library, {
  // ---- ページの出来事（タブを閉じる・切りかえる前に、保存をブラウザに書きこむ）
  MojiRegisterPage: function () {
    if (typeof document === "undefined" || window.__mojiPage) return;
    window.__mojiPage = true;
    var send = function (method) {
      try { SendMessage("App", method); } catch (e) { }
    };
    document.addEventListener("visibilitychange", function () {
      send(document.hidden ? "OnPageHidden" : "OnPageVisible");
    });
    window.addEventListener("pagehide", function () { send("OnPageHidden"); });
    // iOS Safari などで、さわるまで音が出ない・マイクがとれない ので、さわったときに再開する
    var resume = function () {
      var list = window.__mojiAudioContexts || [];
      for (var i = 0; i < list.length; i++) {
        try { if (list[i].state === "suspended") list[i].resume(); } catch (e) { }
      }
    };
    document.addEventListener("pointerdown", resume, true);
    document.addEventListener("touchend", resume, true);
    document.addEventListener("keydown", resume, true);
  },

  // ---- 保存の同期（persistentDataPath -> IndexedDB）。つづけて呼ばれても、まとめて 1 回に
  MojiSyncFs: function () {
    if (window.__mojiSyncTimer) clearTimeout(window.__mojiSyncTimer);
    window.__mojiSyncTimer = setTimeout(function () {
      window.__mojiSyncTimer = null;
      try { FS.syncfs(false, function (err) { if (err) console.warn("syncfs", err); }); } catch (e) { }
    }, 250);
  },

  // ---- 読み上げ（日本語）
  MojiCanSpeak: function () {
    return (typeof window !== "undefined" && "speechSynthesis" in window) ? 1 : 0;
  },

  MojiSpeak: function (textPtr, pitch, rate) {
    try {
      if (!("speechSynthesis" in window)) return;
      var text = UTF8ToString(textPtr);
      var u = new SpeechSynthesisUtterance(text);
      u.lang = "ja-JP";
      u.pitch = Math.max(0, Math.min(2, pitch));
      u.rate = Math.max(0.5, Math.min(2, rate));
      var voices = window.speechSynthesis.getVoices() || [];
      for (var i = 0; i < voices.length; i++) {
        if (voices[i].lang && voices[i].lang.indexOf("ja") === 0) { u.voice = voices[i]; break; }
      }
      window.speechSynthesis.cancel();
      window.speechSynthesis.speak(u);
    } catch (e) { console.warn("speak", e); }
  },

  // ノッチ・ホームバーなど、画面の端の かくれる はば（画面に対する割合）。side: 0 左 1 上 2 右 3 下
  MojiSafeInset: function (side) {
    try {
      var el = window.__mojiSafeEl;
      if (!el) {
        el = document.createElement("div");
        el.style.cssText = "position:fixed;left:0;top:0;width:0;height:0;visibility:hidden;pointer-events:none;" +
          "padding-left:env(safe-area-inset-left);padding-top:env(safe-area-inset-top);" +
          "padding-right:env(safe-area-inset-right);padding-bottom:env(safe-area-inset-bottom);";
        document.body.appendChild(el);
        window.__mojiSafeEl = el;
      }
      var cs = window.getComputedStyle(el);
      var v = [cs.paddingLeft, cs.paddingTop, cs.paddingRight, cs.paddingBottom][side];
      var px = parseFloat(v) || 0;
      var total = side % 2 == 0 ? window.innerWidth : window.innerHeight;
      return total > 0 ? px / total : 0;
    } catch (e) { return 0; }
  },

  MojiVibrate: function (ms) {
    try { if (navigator.vibrate) navigator.vibrate(ms); } catch (e) { }
  },

  // ---- マイク。状態: 0 なし / 1 ゆるしをまつ / 2 録音中 / 3 録音できた / -1 つかえない・ことわられた
  MojiMicStart: function () {
    var M = window.__mojiMic || (window.__mojiMic = { state: 0, chunks: [], level: 0, data: null, rate: 16000 });
    if (M.state === 1 || M.state === 2) return;
    M.chunks = [];
    M.data = null;
    M.level = 0;
    if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) { M.state = -1; return; }
    M.state = 1;
    var begin = function (stream) {
      try {
        var Ctx = window.AudioContext || window.webkitAudioContext;
        var ctx = new Ctx();
        (window.__mojiAudioContexts = window.__mojiAudioContexts || []).push(ctx);
        if (ctx.state === "suspended") ctx.resume();
        var src = ctx.createMediaStreamSource(stream);
        var proc = ctx.createScriptProcessor(4096, 1, 1);
        proc.onaudioprocess = function (e) {
          if (M.state !== 2) return;
          var input = e.inputBuffer.getChannelData(0);
          M.chunks.push(new Float32Array(input));
          var s = 0;
          for (var i = 0; i < input.length; i += 4) s += input[i] * input[i];
          M.level = Math.sqrt(s / (input.length / 4));
        };
        var mute = ctx.createGain();
        mute.gain.value = 0;
        src.connect(proc);
        proc.connect(mute);
        mute.connect(ctx.destination);
        M.ctx = ctx; M.stream = stream; M.src = src; M.proc = proc; M.mute = mute;
        M.inRate = ctx.sampleRate;
        M.state = 2;
      } catch (e) {
        console.warn("mic", e);
        M.state = -1;
      }
    };
    navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true } })
      .then(begin)
      .catch(function (err) { console.warn("mic denied", err); M.state = -1; });
  },

  MojiMicStop: function () {
    var M = window.__mojiMic;
    if (!M) return;
    if (M.state !== 2) { if (M.state === 1) M.state = 0; return; }
    try { M.proc.disconnect(); M.src.disconnect(); M.mute.disconnect(); } catch (e) { }
    try { M.stream.getTracks().forEach(function (t) { t.stop(); }); } catch (e) { }
    try { M.ctx.close(); } catch (e) { }
    // つなげて 16000 Hz にへらす（平均をとって）
    var total = 0;
    for (var i = 0; i < M.chunks.length; i++) total += M.chunks[i].length;
    var all = new Float32Array(total);
    var off = 0;
    for (var i = 0; i < M.chunks.length; i++) { all.set(M.chunks[i], off); off += M.chunks[i].length; }
    var outRate = 16000;
    var ratio = (M.inRate || 48000) / outRate;
    var n = Math.floor(total / ratio);
    var out = new Float32Array(n);
    for (var j = 0; j < n; j++) {
      var a = Math.floor(j * ratio), b = Math.min(total, Math.floor((j + 1) * ratio));
      var s = 0;
      for (var k = a; k < b; k++) s += all[k];
      out[j] = b > a ? s / (b - a) : 0;
    }
    M.data = out;
    M.rate = outRate;
    M.chunks = [];
    M.state = 3;
    M.level = 0;
  },

  MojiMicState: function () {
    var M = window.__mojiMic;
    return M ? M.state : 0;
  },

  MojiMicLevel: function () {
    var M = window.__mojiMic;
    return M ? M.level : 0;
  },

  MojiMicLength: function () {
    var M = window.__mojiMic;
    return M && M.data ? M.data.length : 0;
  },

  MojiMicRate: function () {
    var M = window.__mojiMic;
    return M ? M.rate : 16000;
  },

  MojiMicCopy: function (ptr, length) {
    var M = window.__mojiMic;
    if (!M || !M.data) return 0;
    var n = Math.min(length, M.data.length);
    HEAPF32.set(M.data.subarray(0, n), ptr >> 2);
    M.data = null;
    M.state = 0;
    return n;
  },
});
