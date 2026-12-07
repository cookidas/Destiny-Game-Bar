(function () {
  if (window.__dgbDomTranslatorReady) return;
  window.__dgbDomTranslatorReady = true;

  var SKIP_SELECTOR = 'script,style,noscript,textarea,input,select,code,pre,svg,math,canvas,iframe,audio,video,.notranslate,[translate="no"]';
  var BLOCK_TAGS = {
    P: 1, LI: 1, H1: 1, H2: 1, H3: 1, H4: 1, H5: 1, H6: 1,
    TD: 1, TH: 1, DT: 1, DD: 1, BLOCKQUOTE: 1, FIGCAPTION: 1,
    SUMMARY: 1, CAPTION: 1, LABEL: 1, BUTTON: 1, OPTION: 1,
    DIV: 1, SECTION: 1, ARTICLE: 1, HEADER: 1, FOOTER: 1,
    ASIDE: 1, NAV: 1, MAIN: 1, DETAILS: 1, FIGURE: 1, FORM: 1,
    FIELDSET: 1, UL: 1, OL: 1, DL: 1, TABLE: 1, TR: 1, HR: 1
  };
  var VOID_OR_MEDIA = { BR: 1, IMG: 1, SVG: 1, PICTURE: 1, INPUT: 1, HR: 1, WBR: 1 };

  function isSkipped(el) {
    if (!el || el.nodeType !== 1) return true;
    if (el.closest && el.closest(SKIP_SELECTOR)) return true;
    var style = window.getComputedStyle(el);
    if (style && (style.display === 'none' || style.visibility === 'hidden')) return true;
    return false;
  }

  function hasTranslatableText(str) {
    if (!str) return false;
    var s = str.replace(/\s+/g, ' ').trim();
    if (s.length < 2) return false;
    // Support translating from any script (Latin, Hangul, CJK, Cyrillic, etc.) into the chosen language.
    return /\p{L}/u.test(s);
  }

  function hasDirectText(el) {
    for (var i = 0; i < el.childNodes.length; i++) {
      var n = el.childNodes[i];
      if (n.nodeType === 3 && n.nodeValue && n.nodeValue.trim().length > 0) return true;
    }
    return false;
  }

  function hasBlockChildWithText(el) {
    for (var i = 0; i < el.children.length; i++) {
      var ch = el.children[i];
      if (isSkipped(ch)) continue;
      if (BLOCK_TAGS[ch.tagName] && hasTranslatableText(ch.textContent)) return true;
      if (hasBlockChildWithText(ch)) return true;
    }
    return false;
  }

  function snapshotTree(el, map) {
    var children = [];
    for (var i = 0; i < el.childNodes.length; i++) {
      var n = el.childNodes[i];
      if (n.nodeType === 3) {
        children.push({ type: 3, node: n, text: n.nodeValue });
      } else if (n.nodeType === 1) {
        children.push({ type: 1, node: n });
        if (!VOID_OR_MEDIA[n.tagName] && !isSkipped(n)) {
          snapshotTree(n, map);
        }
      }
    }
    map.push({ parent: el, children: children });
  }

  function restoreTree(snapshots) {
    for (var i = snapshots.length - 1; i >= 0; i--) {
      var snap = snapshots[i];
      var parent = snap.parent;
      while (parent.firstChild) parent.removeChild(parent.firstChild);
      for (var j = 0; j < snap.children.length; j++) {
        var c = snap.children[j];
        if (c.type === 3) c.node.nodeValue = c.text;
        parent.appendChild(c.node);
      }
    }
  }

  function escapeHtml(text) {
    return text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
  }

  function serializeChildren(el, inlineMap, groupIndices) {
    var out = '';
    for (var i = 0; i < el.childNodes.length; i++) {
      var n = el.childNodes[i];
      if (n.nodeType === 3) {
        out += escapeHtml(n.nodeValue || '');
      } else if (n.nodeType === 1) {
        var idx = inlineMap.length;
        inlineMap.push(n);
        if (VOID_OR_MEDIA[n.tagName] || isSkipped(n) || !hasTranslatableText(n.textContent)) {
          out += '<v' + idx + '></v' + idx + '>';
        } else {
          if (groupIndices) groupIndices.push(idx);
          out += '<g' + idx + '>' + serializeChildren(n, inlineMap, groupIndices) + '</g' + idx + '>';
        }
      }
    }
    return out;
  }

  function collectLeafTextNodes(el, results) {
    for (var i = 0; i < el.childNodes.length; i++) {
      var n = el.childNodes[i];
      if (n.nodeType === 3) {
        if (hasTranslatableText(n.nodeValue)) {
          results.push({
            mode: 'textnode',
            node: n,
            orig: n.nodeValue,
            payload: n.nodeValue.replace(/\s+/g, ' ').trim()
          });
        }
      } else if (n.nodeType === 1 && !isSkipped(n) && !BLOCK_TAGS[n.tagName]) {
        collectLeafTextNodes(n, results);
      }
    }
  }

  function collectBlocks() {
    var entries = [];
    var visited = new WeakSet();

    function walk(el) {
      if (!el || el.nodeType !== 1 || visited.has(el) || isSkipped(el)) return;

      var isBlock = !!BLOCK_TAGS[el.tagName];
      if (isBlock) {
        if (!hasTranslatableText(el.textContent)) return;

        if (!hasBlockChildWithText(el)) {
          visited.add(el);
          var hasElemChildren = el.children && el.children.length > 0;
          if (!hasElemChildren) {
            var origText = el.textContent || '';
            var norm = origText.replace(/\s+/g, ' ').trim();
            if (hasTranslatableText(norm)) {
              entries.push({ mode: 'text', el: el, orig: origText, payload: norm });
            }
          } else {
            var snapshots = [];
            snapshotTree(el, snapshots);
            var inlineMap = [];
            var groupIndices = [];
            var markup = serializeChildren(el, inlineMap, groupIndices).replace(/\s+/g, ' ').trim();
            if (hasTranslatableText(markup) && markup.length <= 2400) {
              entries.push({
                mode: 'html',
                el: el,
                snapshots: snapshots,
                inlineMap: inlineMap,
                groupIndices: groupIndices,
                payload: markup
              });
            } else {
              for (var k = 0; k < el.children.length; k++) walk(el.children[k]);
            }
          }
          return;
        }

        if (hasDirectText(el)) {
          collectLeafTextNodes(el, entries);
        }
        for (var j = 0; j < el.children.length; j++) {
          var child = el.children[j];
          if (BLOCK_TAGS[child.tagName]) {
            walk(child);
          } else if (!isSkipped(child) && hasTranslatableText(child.textContent)) {
            if (!hasBlockChildWithText(child)) {
              var s = [];
              snapshotTree(child, s);
              var im = [];
              var gi = [];
              var mk = serializeChildren(child, im, gi).replace(/\s+/g, ' ').trim();
              if (hasTranslatableText(mk)) {
                entries.push({
                  mode: im.length > 0 ? 'html' : 'text',
                  el: child,
                  orig: child.textContent || '',
                  snapshots: s,
                  inlineMap: im,
                  groupIndices: gi,
                  payload: im.length > 0 ? mk : (child.textContent || '').replace(/\s+/g, ' ').trim()
                });
              }
            } else {
              walk(child);
            }
          }
        }
        return;
      }

      for (var i = 0; i < el.children.length; i++) walk(el.children[i]);
    }

    if (document.body) walk(document.body);
    window.__dgbBlockEntries = entries;
    return entries.map(function (e) { return e.payload; });
  }

  function collectParsedGroupIndices(node, found) {
    for (var i = 0; i < node.childNodes.length; i++) {
      var ch = node.childNodes[i];
      if (ch.nodeType !== 1) continue;
      var m = /^G(\d+)$/.exec(ch.tagName);
      if (m) found.add(parseInt(m[1], 10));
      collectParsedGroupIndices(ch, found);
    }
  }

  function applyHtmlEntry(entry, translatedMarkup) {
    if (!entry.el || !entry.el.isConnected) return false;
    var parser = new DOMParser();
    var doc = parser.parseFromString('<div>' + translatedMarkup + '</div>', 'text/html');
    var wrapper = doc.body && doc.body.firstChild;
    if (!wrapper) return false;

    // Preserve interactive/formatted inline elements (<gN>): if the translator dropped any, keep original DOM intact.
    if (entry.groupIndices && entry.groupIndices.length > 0) {
      var foundGroups = new Set();
      collectParsedGroupIndices(wrapper, foundGroups);
      for (var g = 0; g < entry.groupIndices.length; g++) {
        if (!foundGroups.has(entry.groupIndices[g])) return false;
      }
    }

    var used = new Set();

    function buildNode(parsedNode) {
      if (parsedNode.nodeType === 3) {
        return document.createTextNode(parsedNode.nodeValue || '');
      }
      if (parsedNode.nodeType !== 1) return null;

      var tag = parsedNode.tagName;
      var m = /^([GV])(\d+)$/.exec(tag);
      if (m) {
        var kind = m[1];
        var idx = parseInt(m[2], 10);
        var liveEl = entry.inlineMap[idx];
        if (liveEl && !used.has(idx)) {
          used.add(idx);
          if (kind === 'G') {
            while (liveEl.firstChild) liveEl.removeChild(liveEl.firstChild);
            for (var i = 0; i < parsedNode.childNodes.length; i++) {
              var rebuilt = buildNode(parsedNode.childNodes[i]);
              if (rebuilt) liveEl.appendChild(rebuilt);
            }
          }
          return liveEl;
        }
      }

      var frag = document.createDocumentFragment();
      for (var j = 0; j < parsedNode.childNodes.length; j++) {
        var ch = buildNode(parsedNode.childNodes[j]);
        if (ch) frag.appendChild(ch);
      }
      return frag;
    }

    var frag = document.createDocumentFragment();
    for (var i = 0; i < wrapper.childNodes.length; i++) {
      var out = buildNode(wrapper.childNodes[i]);
      if (out) frag.appendChild(out);
    }

    for (var idx = 0; idx < entry.inlineMap.length; idx++) {
      if (!used.has(idx)) {
        var orphan = entry.inlineMap[idx];
        if (orphan && VOID_OR_MEDIA[orphan.tagName]) {
          frag.appendChild(orphan);
        }
      }
    }

    while (entry.el.firstChild) entry.el.removeChild(entry.el.firstChild);
    entry.el.appendChild(frag);
    return true;
  }

  window.__dgbExtractBlocks = function () {
    return JSON.stringify(collectBlocks());
  };

  window.__dgbApplyBlocks = function (translations) {
    var entries = window.__dgbBlockEntries || [];
    for (var i = 0; i < entries.length && i < translations.length; i++) {
      var t = translations[i];
      if (typeof t !== 'string' || !t.length) continue;
      var e = entries[i];
      if (e.mode === 'text') {
        if (e.el && e.el.isConnected) e.el.textContent = t;
      } else if (e.mode === 'textnode') {
        if (e.node && e.node.isConnected) e.node.nodeValue = t;
      } else if (e.mode === 'html') {
        applyHtmlEntry(e, t);
      }
    }
    return entries.length;
  };

  window.__dgbRestoreBlocks = function () {
    var entries = window.__dgbBlockEntries || [];
    for (var i = entries.length - 1; i >= 0; i--) {
      var e = entries[i];
      if (e.mode === 'text') {
        if (e.el && e.el.isConnected) e.el.textContent = e.orig;
      } else if (e.mode === 'textnode') {
        if (e.node && e.node.isConnected) e.node.nodeValue = e.orig;
      } else if (e.mode === 'html') {
        if (e.el && e.el.isConnected) restoreTree(e.snapshots);
      }
    }
  };
})();
