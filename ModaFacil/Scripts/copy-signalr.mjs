import { copyFileSync, mkdirSync } from "node:fs";

mkdirSync("./wwwroot/lib/signalr", { recursive: true });
copyFileSync("./node_modules/@microsoft/signalr/dist/browser/signalr.min.js", "./wwwroot/lib/signalr/signalr.min.js");
