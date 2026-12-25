// 団体のファイル（games/MiniRing.Arena/Orgs/<id>.json）を読む。注釈（//）は行の途中にもあるので、文字列はそのまま残し、注釈だけを落とす。
const parse = (text) => JSON.parse(text.replace(/^\uFEFF/, '').replace(/"(?:\\.|[^"\\])*"|\/\/.*$/gm, (m) => (m[0] === '"' ? m : '')));

module.exports = { parse };
