# Выпуск новой версии Flowdeck

## 1. Проверка приватных данных

Никогда не добавляйте в коммит:

- `saved/apps_config.json`;
- `saved/launcher_settings.json`;
- `saved/Backups`;
- `saved/ProfileIcons`;
- экспортированные `.flowdeckprofile`;
- локальный `Flowdeck.exe` из корня проекта.

Проверка:

```powershell
git status --short
git check-ignore -v saved/apps_config.json saved/launcher_settings.json Flowdeck.exe
```

## 2. Локальная проверка

```powershell
dotnet restore Flowdeck.sln
dotnet build Flowdeck.sln -c Release
dotnet run --project tests/Flowdeck.SmokeTests/Flowdeck.SmokeTests.csproj -c Release --no-build
dotnet run --project tests/Flowdeck.ShortcutTests/Flowdeck.ShortcutTests.csproj -c Release --no-build
```

Ожидаемый итог smoke-теста:

```text
SEARCH_LAYOUT_HEADER_DROP_BACKUP_SETTINGS_SMOKE_PASS
```

## 3. Публикация single-file EXE

```powershell
dotnet publish src/Flowdeck/Flowdeck.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o artifacts/Flowdeck-win-x64
```

## 4. Контрольная сумма

```powershell
Get-FileHash artifacts/Flowdeck-win-x64/Flowdeck.exe -Algorithm SHA256
```

Добавьте полученный SHA-256 в описание GitHub Release.

## 5. Версия и тег

После фиксации изменений:

```powershell
git tag -a v1.1.0 -m "Flowdeck v1.1.0"
git push origin main
git push origin v1.1.0
```

Тег `v*` запускает workflow сборки. Готовый EXE появится в артефактах GitHub Actions.

## 6. GitHub Release

В релиз рекомендуется добавить:

- краткий список изменений;
- системные требования;
- `Flowdeck.exe` или ZIP с ним;
- SHA-256 файла;
- предупреждение, что `saved` не входит в релиз и создаётся локально.

