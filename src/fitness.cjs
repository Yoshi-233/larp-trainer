// SPDX-License-Identifier: GPL-3.0-or-later
'use strict';
const fs = require('node:fs');
const path = require('node:path');

// Field identities and per-protagonist limits are documented by NotHGM / Save Garage.
const people = {
    jason: {record: '$0x6e3c5198', character: '0x257e5bac', owner: 0x25350e5c, strength: 3},
    lucia: {record: '$0x149f1b42', character: '0x2fe5af54', owner: 0xb3634b85, strength: 4}
};
function oneIndex(array, test, name) {
    if (!Array.isArray(array)) throw Error('Missing ' + name);
    const matches = array.flatMap((item, i) => test(item) ? [i] : []);
    if (matches.length !== 1) throw Error('Expected exactly one ' + name);
    return matches[0];
}
function training(document, who) {
    const person = people[who];
    if (!person) throw Error('Unsupported character');
    const root = document.root;
    const changes = [];
    const read = keys => keys.reduce((value, key) => value[key], root);
    function block(list, group, id) {
        const index = oneIndex(root[list], item => item[group] && Object.hasOwn(item[group], id), id);
        return [list, index, group, id];
    }
    function set(keys, value) {
        const old = read(keys);
        if (!Number.isSafeInteger(old) || old < 0 || !document.numbers.has(JSON.stringify(keys)))
            throw Error('Unsupported numeric field ' + keys.join('/'));
        if (old !== value) changes.push({path: keys, value});
    }
    const character = block('ScriptSaveBlocks', '$0x24d043f2', '$0x46f14889').concat('$0x45a134ec', person.record);
    const fields = read(character);
    const weight = fields.$0x1f03ac22;
    const strength = fields.$0x2c4379f2;
    const cardio = fields.$0x381bd0ae;
    for (const [v, cap] of [[weight, 3], [strength, person.strength], [cardio, 3]]) {
        if (!Number.isInteger(v) || v < 0 || v > cap) throw Error('Unexpected physique levels');
    }
    set(character.concat('$0x2c4379f2'), person.strength);
    set(character.concat('$0x381bd0ae'), 3);
    set(character.concat('$0x98a91935'), 4 * person.strength + weight);
    if (strength !== person.strength) {
        set(character.concat('$0x6d5fdcac'), 0);
        set(character.concat('$0x9e5680ec'), 0);
    }
    if (cardio !== 3) {
        set(character.concat('$0xbbacaf36'), 0);
        set(character.concat('$0x62d12a89'), 0);
    }
    const attrs = block('CodeSaveBlocks', '$0x7a47cb05', '$0x22a87829').concat('$0xdad204f6');
    const index = oneIndex(read(attrs), item => item.$0xacec22be?.$data === person.character, 'character attributes');
    set(attrs.concat(index, '$0x749dbb9e', '$data', 29), 100);

    const stats = block('CodeSaveBlocks', '$0x7a47cb05', '$0x0635cbd9');
    const store = read(stats);
    const columns = ['$0x92f37a48', '$0x4d20ff5b', '$0x46be9d78'];
    const names = ['$0x50983a95', '$0x592f1d24', '$0xe93457ea'].map(key => store[key].$data);
    function stat(base, qualifier, optional) {
        const matches = [];
        for (const g of ['$0x085ee24c', '$0x456ae73c', '$0xa17a2c2b', '$0x40ee3695']) {
            if (!store[g]) continue;
            const group = store[g], valueKey = '$0x450ce2f0';
            const column = key => Array.isArray(group[key]) ? group[key] : group[key].$data;
            const values = column(valueKey), indices = columns.map(column);
            if (indices.some(arr => arr.length !== values.length)) throw Error('Misaligned stat columns');
            for (let i = 0; i < values.length; i++) {
                if (![base, qualifier, person.owner].every((id, j) => names[j][indices[j][i]] >>> 0 === id)) continue;
                matches.push(stats.concat(g, valueKey, ...(Array.isArray(group[valueKey]) ? [] : ['$data']), i));
            }
        }
        if (optional && !matches.length) return null;
        if (matches.length !== 1) throw Error('Missing or ambiguous stat ' + base.toString(16));
        return matches[0];
    }
    const cardioId = 0x151fa137;
    set(stat(0x29bf0dee, 0xba36579a), person.strength);
    set(stat(0x29bf0dee, cardioId), 3);
    const ups = stat(0x6a2101ee, cardioId, true);
    const downs = stat(hash('numleveldowns'), cardioId, true);
    if (ups && downs) set(ups, 3 + read(downs));
    return {strength, cardio, maxStrength: person.strength, weight, changes};
}
function hash(text) {
    let value = 0;
    for (const ch of text) {
        value = (value + ch.charCodeAt(0)) >>> 0;
        value = (value + (value << 10)) >>> 0;
        value ^= value >>> 6;
    }
    value = (value + (value << 3)) >>> 0;
    value ^= value >>> 11;
    return (value + (value << 15)) >>> 0;
}
function main() {
    const [editor, who, source, destination] = process.argv.slice(2);
    const codec = require(path.join(editor, 'vendor', 'jsav-document.cjs'));
    const input = fs.readFileSync(source);
    const original = codec.parseDocument(input);
    const before = training(original, who);
    const edited = before.changes.length ? codec.patchNumbers(original, before.changes) : input;
    const after = training(codec.parseDocument(edited), who);
    if (after.changes.length || after.weight !== before.weight) throw Error('Fitness verification failed');
    fs.writeFileSync(destination, edited, {flag: 'wx'});
    process.stdout.write(JSON.stringify({strength: before.strength + 1, maxStrength: before.maxStrength + 1,
        cardio: before.cardio + 1, maxCardio: 4, edits: before.changes.length}) + '\n');
}
if (require.main === module) {
    try { main(); } catch (e) { console.error(e.message); process.exitCode = 1; }
}
