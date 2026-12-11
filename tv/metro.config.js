const path = require('node:path');
const { getDefaultConfig } = require('expo/metro-config');

const config = getDefaultConfig(__dirname);
const contractsRoot = path.resolve(__dirname, '../packages/contracts');
config.watchFolders = [...new Set([...(config.watchFolders ?? []), contractsRoot])];

module.exports = config;
