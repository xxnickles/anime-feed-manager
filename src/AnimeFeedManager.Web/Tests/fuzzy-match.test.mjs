import { test } from "node:test";
import assert from "node:assert/strict";
import { fuzzyMatch, highlightMatch } from "../wwwroot/scripts/fuzzy-match.js";

// Expected: null, or "<index>: <title with [matched] spans>".
const render = (titles, result) => {
    if (!result) return null;
    const title = titles[result.index];
    let out = "";
    let at = 0;
    for (const [start, end] of result.ranges) {
        out += title.substring(at, start) + "[" + title.substring(start, end) + "]";
        at = end;
    }
    return `${result.index}: ${out}${title.substring(at)}`;
};

const frieren = ["Sousou no Frieren", "Frieren: Beyond Journey's End", "葬送のフリーレン"];

const cases = [
    // Blank query
    ["", ["Dandadan"], "0: Dandadan"],
    ["   ", ["Dandadan"], "0: Dandadan"],
    ["", [], null],

    // Token length rules
    ["f", frieren, "0: Sousou no [F]rieren"],
    ["r", ["Sousou no Frieren"], null],
    ["ie", frieren, "0: Sousou no Fr[ie]ren"],
    ["fn", ["Frieren"], null],
    ["frrn", frieren, "0: Sousou no [Fr]ie[r]e[n]"],
    ["snf", ["Sousou no Frieren"], null],
    ["frn", ["Fate Frieren"], "0: Fate [Fr]iere[n]"],

    // Case, multi-word, title order
    ["FRIEREN", frieren, "0: Sousou no [Frieren]"],
    ["frieren sousou", frieren, "0: [Sousou] no [Frieren]"],
    ["apothecary sousou", ["Sousou no Frieren", "The Apothecary Diaries"], null],
    ["apothecary", ["Kusuriya no Hitorigoto", "The Apothecary Diaries"], "1: The [Apothecary] Diaries"],
    ["jjk", ["Jujutsu Kaisen", "Sorcery Fight", "JJK"], "2: [JJK]"],
    ["dandadan", [null, "Dandadan"], "1: [Dandadan]"],

    // Romanization folding and accents
    ["sosou", frieren, "0: [Sousou] no Frieren"],
    ["okami koshinryo", ["Ookami to Koushinryou"], "0: [Ookami] to [Koushinryou]"],
    ["kaiju", ["Kaijuu 8-gou"], "0: [Kaijuu] 8-gou"],
    ["shonen", ["Shōnen"], "0: [Shōnen]"],
    ["kaijū", ["Kaiju No. 8"], "0: [Kaiju] No. 8"],
    ["ou", ["Ore dake Level Up na Ken"], "0: [O]re dake Level Up na Ken"],

    // Punctuation and digits
    ["journeys", frieren, "1: Frieren: Beyond [Journey's] End"],
    ["8", ["Kaijuu 8-gou"], "0: Kaijuu [8]-gou"],

    // Japanese
    ["葬送", frieren, "2: [葬送]のフリーレン"],
    ["送", frieren, "2: 葬[送]のフリーレン"],
    ["ダン", ["ダンダダン"], "0: [ダン]ダダン"],
    ["8", ["怪獣８号"], "0: 怪獣[８]号"]
];

for (const [query, titles, expected] of cases) {
    test(`fuzzyMatch(${JSON.stringify(query)}) on ${JSON.stringify(titles)}`, () => {
        assert.equal(render(titles, fuzzyMatch(query, titles)), expected);
    });
}

test("highlightMatch wraps ranges in marks and keeps the rest as text", () => {
    globalThis.document = {
        createTextNode: (text) => ({ text }),
        createElement: (tag) => ({ tag, textContent: "" })
    };
    const element = { replaceChildren(...nodes) { this.nodes = nodes; } };

    highlightMatch(element, "Sousou no Frieren", [[0, 2], [10, 13]]);
    assert.deepEqual(element.nodes, [
        { tag: "mark", textContent: "So" },
        { text: "usou no " },
        { tag: "mark", textContent: "Fri" },
        { text: "eren" }
    ]);

    highlightMatch(element, "Dandadan", []);
    assert.deepEqual(element.nodes, [{ text: "Dandadan" }]);
});
