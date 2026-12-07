import fs from 'node:fs/promises';
import assert from 'node:assert/strict';
import { Window } from 'happy-dom';

const root = new URL('../', import.meta.url);
const script = await fs.readFile(new URL('DimGameBar/DomTranslator.js', root), 'utf8');

function createTestWindow(html) {
  const window = new Window({
    url: 'https://d2raidguide.com/',
    settings: { enableJavaScriptEvaluation: true, disableJavaScriptFileLoading: true, disableCSSFileLoading: true },
  });
  window.document.body.innerHTML = html;
  window.eval(script);
  return window;
}

// 1. Plain text block extraction, translation, and exact restoration
{
  const win = createTestWindow('<h1 id="title">Vault of Glass Guide</h1><p id="sub">Prepare your weapons.</p>');
  try {
    const blocks = JSON.parse(win.__dgbExtractBlocks());
    assert.deepEqual(blocks, ['Vault of Glass Guide', 'Prepare your weapons.']);

    win.__dgbApplyBlocks(['유리 금고 가이드', '무기를 준비하세요.']);
    assert.equal(win.document.getElementById('title').textContent, '유리 금고 가이드');
    assert.equal(win.document.getElementById('sub').textContent, '무기를 준비하세요.');

    win.__dgbRestoreBlocks();
    assert.equal(win.document.getElementById('title').textContent, 'Vault of Glass Guide');
    assert.equal(win.document.getElementById('sub').textContent, 'Prepare your weapons.');
  } finally {
    await win.happyDOM.close();
  }
}

// 2. Inline <gN> + <vN> preservation, reordering, live event listener retention, and restoration
{
  const win = createTestWindow(
    '<p id="p">Defeat <a id="link" href="https://example.com">The Witness</a> <img id="icon" src="x.png"> now.</p>'
  );
  try {
    const link = win.document.getElementById('link');
    const icon = win.document.getElementById('icon');
    let clicks = 0;
    link.addEventListener('click', () => { clicks++; });

    const blocks = JSON.parse(win.__dgbExtractBlocks());
    assert.equal(blocks.length, 1);
    assert.equal(blocks[0], 'Defeat <g0>The Witness</g0> <v1></v1> now.');

    // Reorder <g0> and <v1> in translated sentence
    win.__dgbApplyBlocks(['지금 <g0>목격자</g0>를 <v1></v1> 처치하세요.']);
    const p = win.document.getElementById('p');
    assert.equal(p.textContent, '지금 목격자를  처치하세요.');
    assert.equal(win.document.getElementById('link'), link, 'Live <a> element reference must be preserved');
    assert.equal(win.document.getElementById('icon'), icon, 'Live <img> element reference must be preserved');
    link.dispatchEvent(new win.Event('click'));
    assert.equal(clicks, 1, 'Event listener on live <a> must remain active');

    win.__dgbRestoreBlocks();
    assert.equal(p.textContent, 'Defeat The Witness  now.');
    assert.equal(win.document.getElementById('link'), link);
    assert.equal(win.document.getElementById('icon'), icon);
  } finally {
    await win.happyDOM.close();
  }
}

// 3. Dropped <gN> tag defense: keep original DOM intact instead of losing interactive links
{
  const win = createTestWindow(
    '<p id="p">Open <a id="safe-link" href="https://example.com">Raid Map</a> for callouts.</p>'
  );
  try {
    const blocks = JSON.parse(win.__dgbExtractBlocks());
    assert.equal(blocks[0], 'Open <g0>Raid Map</g0> for callouts.');

    // Translator response drops <g0> completely
    win.__dgbApplyBlocks(['브리핑용 레이드 지도를 여세요.']);
    const p = win.document.getElementById('p');
    assert.equal(p.textContent, 'Open Raid Map for callouts.', 'Original block must stay intact when <gN> is dropped');
    assert.ok(win.document.getElementById('safe-link'), 'Interactive <a> element must not be lost');
  } finally {
    await win.happyDOM.close();
  }
}

// 4. XSS sanitization: untrusted HTML tags in translated markup must not be injected into DOM
{
  const win = createTestWindow('<p id="p">Read <strong>this note</strong> carefully.</p>');
  try {
    const blocks = JSON.parse(win.__dgbExtractBlocks());
    assert.equal(blocks[0], 'Read <g0>this note</g0> carefully.');

    win.__dgbApplyBlocks(['<script>window.__xss=true</script><img src="evil" onerror="window.__xss=true"><g0>이 메모</g0>를 읽으세요.']);
    assert.equal(win.__xss, undefined, 'Injected script must never execute');
    assert.equal(win.document.querySelector('script'), null, 'No <script> element may be inserted');
    assert.equal(win.document.querySelector('img'), null, 'No unmapped <img> element may be inserted');
    assert.equal(win.document.querySelector('#p strong').textContent, '이 메모');
  } finally {
    await win.happyDOM.close();
  }
}

// 5. Skip selector, hidden elements, and detached node resilience
{
  const win = createTestWindow(
    '<div id="keep">Visible text</div>' +
    '<div style="display:none">Hidden text</div>' +
    '<div class="notranslate">Do not translate</div>' +
    '<pre><code>const x = 1;</code></pre>' +
    '<p id="detach">Will be removed</p>'
  );
  try {
    const blocks = JSON.parse(win.__dgbExtractBlocks());
    assert.deepEqual(blocks, ['Visible text', 'Will be removed']);

    // Simulate React unmounting a node before translation returns
    win.document.getElementById('detach').remove();
    win.__dgbApplyBlocks(['보이는 텍스트', '제거됨']);
    assert.equal(win.document.getElementById('keep').textContent, '보이는 텍스트');

    win.__dgbRestoreBlocks();
    assert.equal(win.document.getElementById('keep').textContent, 'Visible text');
  } finally {
    await win.happyDOM.close();
  }
}

console.log('PASS DomTranslator.js (5 test suites: text, inline g/v preservation, dropped-tag defense, XSS sanitization, skip/detached resilience)');
