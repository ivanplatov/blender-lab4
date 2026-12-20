# ЛР № 4 · Вариант 8

Визуализация карты глубины `DepthMap_8.dat` на C# и WPF. Модели освещения — Ламберта, Фонга–Блинна и Орена–Найяра. Экспорт — PLY, OBJ и STL.

Запуск на Windows с .NET 10 SDK — через [run.cmd](run.cmd) или из корня проекта:

```powershell
dotnet run --project lab4/Lab4.csproj -c Release -- lab4/config.json
```

Файл, освещение, камера и формат экспорта задаются в [config.json](lab4/config.json). Код ЛР № 3 находится в [lab3](lab3).
