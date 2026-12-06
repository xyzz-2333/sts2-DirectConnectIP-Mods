# 创意工坊发布资料

公开条目：[IP直连&快速SL ConnectIP&FastSL](https://steamcommunity.com/sharedfiles/filedetails/?id=3851603873)

* `mod_id.txt`：现有条目 ID `3851603873`，更新时必须保留，避免新建重复条目。
* `workshop.json`：实际上传使用的标题、简介、更新说明及 `public` 可见性配置。
* `image.png`：实际发布封面，512×512 PNG，小于 1MB。
* `artwork/`：生成原图与提示词，保留以便后续修改；无需随模组内容上传。

## 恢复上传工作区

1. 准备 STS2 ModUploader，并保留其配套 `steam_api64.dll` 和 `steam_appid.txt`（AppID 为 `2868840`）。
2. 新建上传工作区，将本目录的 `workshop.json`、`image.png`、`mod_id.txt` 复制到工作区根目录。
3. 在工作区下新建 `content`，从仓库的 `build/` 复制 `DirectConnectIP.dll`、`DirectConnectIP.json`、`DirectConnectIP.pck`，再复制仓库根目录的 `LICENSE`。
4. 需要发布新版本时先更新构建产物、版本与 `changeNote`。登录 Steam，在上传器目录执行：

```powershell
.\ModUploader.exe upload -w '上传工作区的路径' -i 3851603873
```

此命令会实际更新公开条目。不要将其他模组的上传目录或条目 ID 混入此工作区。

源码、构建产物、更新历史、许可证和发布资料均随仓库保留；上传器可执行程序、旧版本压缩包、反编译结果、游戏运行时副本、个人日志和构建缓存不属于仓库备份范围。
