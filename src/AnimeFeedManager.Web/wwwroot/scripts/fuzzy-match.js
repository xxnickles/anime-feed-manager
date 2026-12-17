/*
Fuzzy title matching for the series grid.

  fuzzyMatch(query, titles)  -> { index, ranges } | null
    index: first title that matches; ranges: merged [start, end) spans in that title.
    A blank query matches title 0 with no ranges.
  highlightMatch(element, text, ranges)
    Replaces element's content with text, wrapping each range in <mark>.

Every query word must match the same title, in any order:
  1 char  -> start of a word
  2 chars -> anywhere
  3+      -> anywhere, or its letters in order within one word
Accents are stripped and romanization variants fold (ou/oo -> o, uu -> u).
*/

const FOLDS = new Set(["ou", "oo", "uu"]);
// Dropped, not spaced: "journeys" must still match "Journey's".
const APOSTROPHES = /^['’]$/;
// Japanese has no word spaces: every kana/kanji, and whatever follows one, starts a word.
const JAPANESE = /[\p{Script=Han}\p{Script=Hiragana}\p{Script=Katakana}]/u;

// Normalized text plus, per normalized char, the [start, end) span it covers in the original.
function normalize(text) {
    let raw = "";
    const rawMap = [];
    for (let i = 0; i < text.length; i++) {
        let chars = text[i].normalize("NFKD").replace(/\p{M}/gu, "").toLowerCase();
        if (APOSTROPHES.test(chars)) chars = "";
        else if (!/^[\p{L}\p{N}]+$/u.test(chars)) chars = " ";
        for (const c of chars) {
            raw += c;
            rawMap.push([i, i + 1]);
        }
    }

    let value = "";
    const map = [];
    for (let j = 0; j < raw.length; j++) {
        if (FOLDS.has(raw.substring(j, j + 2))) {
            value += raw[j];
            map.push([rawMap[j][0], rawMap[j + 1][1]]);
            j++;
        } else {
            value += raw[j];
            map.push(rawMap[j]);
        }
    }
    return { value, map };
}

const isWordStart = (text, at) => 
    at === 0 || text[at - 1] === " " || JAPANESE.test(text[at]) || JAPANESE.test(text[at - 1]);

function matchWordStart(token, text) {
    for (let at = 0; at < text.length; at++) {
        if (text[at] === token && isWordStart(text, at)) return [[at, at + 1]];
    }
    return null;
}

function matchInOrder(token, text) {
    for (let at = 0; at < text.length; at++) {
        if (text[at] !== token[0] || !isWordStart(text, at)) continue;
        const spans = matchInOrderWithinWord(token, text, at);
        if (spans) return spans;
    }
    return null;
}

function matchInOrderWithinWord(token, text, at) {
    const spans = [[at, at + 1]];
    let next = at + 1;
    for (let i = 1; i < token.length; i++) {
        while (next < text.length && text[next] !== " " && text[next] !== token[i]) next++;
        if (text[next] !== token[i]) return null;
        spans.push([next, next + 1]);
        next++;
    }
    return spans;
}

function matchToken(token, text) {
    if (token.length === 1) return matchWordStart(token, text);
    const at = text.indexOf(token);
    if (at >= 0) return [[at, at + token.length]];
    return token.length >= 3 ? matchInOrder(token, text) : null;
}

function merge(spans) {
    const merged = [];
    for (const [start, end] of spans.slice().sort((a, b) => a[0] - b[0])) {
        const last = merged[merged.length - 1];
        if (last && start <= last[1]) last[1] = Math.max(last[1], end);
        else merged.push([start, end]);
    }
    return merged;
}

function matchTitle(tokens, title) {
    const { value, map } = normalize(title);
    const spans = [];
    for (const token of tokens) {
        const found = matchToken(token, value);
        if (!found) return null;
        for (const [a, b] of found) spans.push([map[a][0], map[b - 1][1]]);
    }
    return merge(spans);
}

export function fuzzyMatch(query, titles) {
    const tokens = normalize(query ?? "").value.split(" ").filter(Boolean);
    if (tokens.length === 0) return titles.length > 0 ? { index: 0, ranges: [] } : null;
    for (let index = 0; index < titles.length; index++) {
        const ranges = titles[index] ? matchTitle(tokens, titles[index]) : null;
        if (ranges) return { index, ranges };
    }
    return null;
}

export function highlightMatch(element, text, ranges) {
    const nodes = [];
    let at = 0;
    for (const [start, end] of ranges ?? []) {
        if (start > at) nodes.push(document.createTextNode(text.substring(at, start)));
        const mark = document.createElement("mark");
        mark.textContent = text.substring(start, end);
        nodes.push(mark);
        at = end;
    }
    if (at < text.length) nodes.push(document.createTextNode(text.substring(at)));
    element.replaceChildren(...nodes);
}

// hyperscript resolves bare names on window; it cannot import.
Object.assign(globalThis, { fuzzyMatch, highlightMatch });
