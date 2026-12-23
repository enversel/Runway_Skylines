const path = require("path");
const MiniCssExtractPlugin = require("mini-css-extract-plugin");
const { id } = require("./mod.json");

module.exports = (env = {}) => {
  let destination;
  if (env.test) {
    destination = path.join(__dirname, ".test-build");
  } else {
    const mods = process.env.CSII_LOCALMODSPATH ||
      (process.env.CSII_USERDATAPATH && path.join(process.env.CSII_USERDATAPATH, "Mods"));
    destination = process.env.RUNWAY_SKYLINES_UI_OUTPUT || (mods && path.join(mods, id));
    if (!destination) throw new Error("Set CSII_LOCALMODSPATH or CSII_USERDATAPATH after installing the CS2 modding toolchain.");
  }

  return {
    mode: "production",
    entry: { [id]: "./src/index.tsx" },
    externalsType: "window",
    externals: {
      react: "React",
      "react-dom": "ReactDOM",
      "cs2/modding": "cs2/modding",
      "cs2/api": "cs2/api",
      "cs2/l10n": "cs2/l10n",
      "cs2/ui": "cs2/ui"
    },
    module: {
      rules: [
        { test: /\.tsx?$/, exclude: /node_modules/, use: "ts-loader" },
        { test: /\.module\.css$/, use: [
          MiniCssExtractPlugin.loader,
          { loader: "css-loader", options: { modules: { localIdentName: "runway_[local]_[hash:base64:5]" } } }
        ]}
      ]
    },
    resolve: { extensions: [".tsx", ".ts", ".js"] },
    output: {
      path: path.resolve(destination),
      filename: "[name].mjs",
      library: { type: "module" },
      publicPath: "coui://ui-mods/"
      // Do not clean this folder: it also contains the game mod DLL.
    },
    experiments: { outputModule: true },
    plugins: [new MiniCssExtractPlugin({ filename: "[name].css" })]
  };
};
