// Injected only into the top-level DIM origin by MainPage.xaml.cs.
// Optimized for high-load gameplay: exact grab-point offset, rAF coalescing, read-before-write hover/preview,
// 60ms hit-test throttling, dynamic pointermove listener, pointer capture, and mid-drag re-render resilience.
(() => {
  // shortcut: mouse-only, in-page HTML5 DnD; remove when UWP WebView2 supports it reliably.
  let active = null;
  let suppressClickUntil = 0;
  const MOVE_OPTS = { capture: true, passive: false };
  const DRAG_THRESHOLD_PX = 4;
  const HOVER_INTERVAL_MS = 60;
  const KEEPALIVE_INTERVAL_MS = 140;

  function emit(type, target, pointer) {
    const dispatchTarget = target && target.isConnected ? target : (document.body || window);
    const event = new DragEvent(type, {
      bubbles: true,
      cancelable: true,
      clientX: pointer.clientX,
      clientY: pointer.clientY,
      screenX: pointer.screenX,
      screenY: pointer.screenY,
      button: 0,
      buttons: pointer.buttons,
      ctrlKey: pointer.ctrlKey,
      shiftKey: pointer.shiftKey,
      altKey: pointer.altKey,
      metaKey: pointer.metaKey,
      dataTransfer: active.data,
    });
    dispatchTarget.dispatchEvent(event);
    return event;
  }

  function movePreview(pointer) {
    if (active && active.preview) {
      const x = pointer.clientX - active.offsetX;
      const y = pointer.clientY - active.offsetY;
      active.preview.style.transform = `translate3d(${x}px,${y}px,0)`;
    }
  }

  function cancelPendingFrame(state) {
    if (state && state.rafId) {
      cancelAnimationFrame(state.rafId);
      state.rafId = 0;
    }
    if (state) state.pending = null;
  }

  function releaseCapture(state) {
    if (state && state.captured) {
      state.captured = false;
      try {
        document.documentElement.releasePointerCapture(state.pointerId);
      } catch {
        // Ignore if capture was already released by the browser.
      }
    }
  }

  function finish(pointer, drop) {
    if (!active) return;
    const state = active;
    cancelPendingFrame(state);
    releaseCapture(state);
    window.removeEventListener('pointermove', onPointerMove, MOVE_OPTS);
    try {
      if (state.dragging) {
        // DIM's backend rechecks canDrop on drop; its cursor effect is not an API result.
        const completed = drop && state.target &&
          (state.accepted || state.target.closest('.sub-bucket'));
        if (completed) emit('drop', state.target, pointer);
        if (!completed) state.data.dropEffect = 'none';
        emit('dragend', state.source, pointer);
        suppressClickUntil = performance.now() + 250;
      }
    } finally {
      state.preview?.remove();
      active = null;
    }
  }

  function hover(pointer, force) {
    const now = performance.now();
    let shouldHitTest = force || !active.lastHoverTime;
    if (!shouldHitTest) {
      const elapsed = now - active.lastHoverTime;
      if (elapsed >= HOVER_INTERVAL_MS) {
        const movedEnough = Math.abs(pointer.clientX - active.lastHoverX) >= 2 ||
          Math.abs(pointer.clientY - active.lastHoverY) >= 2;
        shouldHitTest = movedEnough || elapsed >= KEEPALIVE_INTERVAL_MS;
      }
    }

    // Read (hit-test / React DnD) before write (preview transform) to avoid forced style recalc.
    if (shouldHitTest) {
      active.lastHoverX = pointer.clientX;
      active.lastHoverY = pointer.clientY;
      active.lastHoverTime = now;

      emit('drag', active.source, pointer);

      let target = document.elementFromPoint(pointer.clientX, pointer.clientY);
      active.overlayHit = !!target?.closest('[class*="dragPerfFix"]');
      // DIM's full-screen drag overlay can cover its own inventory drop targets.
      if (active.overlayHit) {
        target = document.elementsFromPoint(pointer.clientX, pointer.clientY)
          .find(node => !active.preview?.contains(node) && node.closest('.sub-bucket'))
          ?.closest('.sub-bucket') || target;
      }
      const allowed = active.data.effectAllowed.toLowerCase();
      active.data.dropEffect = allowed === 'none' ? 'none' :
        allowed === 'copy' || allowed === 'copylink' ? 'copy' :
        allowed === 'link' ? 'link' : 'move';
      if (target !== active.target) {
        if (active.target) emit('dragleave', active.target, pointer);
        active.target = target;
        if (target) emit('dragenter', target, pointer);
      }
      active.accepted = !!target && emit('dragover', target, pointer).defaultPrevented &&
        active.data.dropEffect !== 'none';
    }

    movePreview(pointer);
  }

  function flushMove() {
    if (!active) return;
    active.rafId = 0;
    const pointer = active.pending;
    active.pending = null;
    if (!pointer || !active.dragging) return;
    if ((pointer.buttons & 1) === 0) {
      finish(pointer, false);
      return;
    }
    hover(pointer, false);
  }

  function onPointerMove(event) {
    if (!active || event.pointerId !== active.pointerId) return;
    active.last = event;
    if ((event.buttons & 1) === 0) {
      finish(event, false);
      return;
    }
    if (!active.dragging) {
      if (!active.source.isConnected) {
        finish(event, false);
        return;
      }
      if (Math.hypot(event.clientX - active.start.clientX, event.clientY - active.start.clientY) < DRAG_THRESHOLD_PX) return;
      active.data = new DataTransfer();
      active.data.effectAllowed = 'all';
      // The preview is drawn in-page, so React DnD must not call UWP's native drag-image path.
      active.data.setDragImage = () => {};
      active.dragging = true;
      if (emit('dragstart', active.source, active.start).defaultPrevented) {
        // A cancelled dragstart never produces dragend.
        active.dragging = false;
        suppressClickUntil = performance.now() + 250;
        finish(event, false);
        return;
      }
      try {
        if (typeof document.documentElement.setPointerCapture === 'function') {
          document.documentElement.setPointerCapture(event.pointerId);
          active.captured = true;
        }
      } catch {
        active.captured = false;
      }

      const bounds = active.source.getBoundingClientRect();
      const rawOffsetX = active.start.clientX - bounds.left;
      const rawOffsetY = active.start.clientY - bounds.top;
      active.offsetX = (rawOffsetX >= 0 && rawOffsetX <= bounds.width) ? rawOffsetX : bounds.width / 2;
      active.offsetY = (rawOffsetY >= 0 && rawOffsetY <= bounds.height) ? rawOffsetY : bounds.height / 2;

      const preview = active.source.cloneNode(true);
      preview.removeAttribute('id');
      preview.querySelectorAll('[id]').forEach(node => node.removeAttribute('id'));
      preview.setAttribute('aria-hidden', 'true');
      preview.inert = true;
      preview.style.cssText += `;position:fixed;left:0;top:0;pointer-events:none!important;z-index:2147483647;` +
        `margin:0;width:${bounds.width}px;height:${bounds.height}px;opacity:.82;` +
        `will-change:transform;contain:layout style paint;transform:translate3d(${event.clientX - active.offsetX}px,${event.clientY - active.offsetY}px,0);`;
      document.body.appendChild(preview);
      active.preview = preview;
      event.preventDefault();
      hover(event, true);
      return;
    }

    event.preventDefault();
    active.pending = event;
    if (!active.rafId) {
      active.rafId = requestAnimationFrame(flushMove);
    }
  }

  window.addEventListener('pointerdown', event => {
    if (event.button !== 0 || event.pointerType !== 'mouse' || event.isPrimary === false ||
        !(event.target instanceof Element) ||
        event.target.closest('input, textarea, select, [contenteditable="true"]')) return;
    // Recover cleanly if a previous drag missed pointerup during a load spike.
    if (active) finish(active.last, false);
    const source = event.target.closest('[draggable="true"]');
    if (!source) return;
    active = {
      source,
      pointerId: event.pointerId,
      start: event,
      last: event,
      dragging: false,
      captured: false,
      rafId: 0,
      pending: null,
      offsetX: 0,
      offsetY: 0,
      lastHoverX: 0,
      lastHoverY: 0,
      lastHoverTime: 0,
    };
    window.addEventListener('pointermove', onPointerMove, MOVE_OPTS);
  }, true);

  // Native dragend can terminate React DnD while our synthetic drag is still active.
  for (const type of ['dragstart', 'drag', 'dragenter', 'dragover', 'dragleave', 'drop', 'dragend']) {
    window.addEventListener(type, event => {
      if (event.isTrusted && active) {
        event.preventDefault();
        event.stopImmediatePropagation();
      }
    }, true);
  }

  window.addEventListener('pointerup', event => {
    if (!active || event.pointerId !== active.pointerId) return;
    cancelPendingFrame(active);
    if (active.dragging) hover(event, true);
    finish(event, true);
  }, true);

  window.addEventListener('pointercancel', event => {
    if (active && event.pointerId === active.pointerId) finish(event, false);
  }, true);
  window.addEventListener('pointerout', event => {
    if (active && event.pointerId === active.pointerId && event.relatedTarget === null)
      finish(event, false);
  }, true);
  window.addEventListener('blur', () => { if (active) finish(active.last, false, 'blur'); });
  window.addEventListener('pagehide', () => { if (active) finish(active.last, false); });
  document.addEventListener('visibilitychange', () => {
    if (document.hidden && active) finish(active.last, false);
  });
  window.addEventListener('keydown', event => {
    if (event.key === 'Escape' && active) {
      event.preventDefault();
      finish(active.last, false, 'escape');
    }
  }, true);
  window.addEventListener('click', event => {
    if (performance.now() < suppressClickUntil) {
      event.preventDefault();
      event.stopImmediatePropagation();
    }
  }, true);
})();
