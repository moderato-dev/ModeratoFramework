// pnpm writes the local-pack overrides of peer dependencies as absolute paths; the committed lock file keeps them relative (#474).
const { relative } = require('node:path');

const relativeSpecifier = (specifier) => {
  const path = /^file:(\/.+|[A-Za-z]:[\\/].+)$/.exec(specifier)?.[1];
  return path ? `file:${relative(__dirname, path).replaceAll('\\', '/')}` : specifier;
};

module.exports = {
  hooks: {
    afterAllResolved(lockfile) {
      for (const { peerDependencies } of Object.values(lockfile.packages ?? {}))
        for (const [name, specifier] of Object.entries(peerDependencies ?? {})) peerDependencies[name] = relativeSpecifier(specifier);
      return lockfile;
    },
  },
};
