# 浏览器网页入口

包含启动页面、JavaScript 启动脚本、管理页面和 PWA 部署配置。

## 文件说明

- [`_headers`](_headers) · 定义网页部署的 HTTP 响应头，包括 WebAssembly 多线程需要的隔离头。
- [`dashboard.html`](dashboard.html) · 浏览器端资源管理页面。
- [`favicon.webp`](favicon.webp) · 浏览器页签和书签使用的图标。
- [`index.html`](index.html) · 游戏网页入口，创建游戏画布并加载启动脚本。
- [`main.js`](main.js) · 初始化浏览器端 .NET 运行时，连接网页与游戏启动流程。
- [`manifest.json`](manifest.json) · 声明 PWA 名称、安装图标、启动入口和截图。
- [`service-worker.js`](service-worker.js) · 负责浏览器端资源缓存与离线加载。

## 相关入口

- [启动页面](index.html)
- [启动脚本](main.js)
- [离线缓存](service-worker.js)

## 子目录

- [`assets/`](assets/) · 浏览器界面资源
