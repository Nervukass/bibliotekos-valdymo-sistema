# Bibliotekos valdymo sistema

## PostgreSQL ir Identity

Sistema naudoja PostgreSQL, Entity Framework Core ir ASP.NET Core Identity. Prieš pirmą paleidimą `WebApplication1/appsettings.json` faile arba aplinkos kintamuosiuose nustatykite `ConnectionStrings__DefaultConnection`. Pavyzdys:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=biblioteka;Username=postgres;Password=<slaptazodis>"
$env:SeedAdmin__Email = "admin@example.test"
$env:SeedAdmin__Password = "saugus-ilgas-slaptazodis"
$env:Registration__LibrarianInvitationCode = "pakvietimo-kodas"
dotnet ef database update --project WebApplication1 --startup-project WebApplication1
dotnet run --project WebApplication1
```

Migracijos yra kataloge `WebApplication1/Migrations`. Paleidžiant programą jos vykdomos automatiškai; pradinis administratorius sukuriamas tik tuomet, kai nurodyti abu `SeedAdmin` nustatymai. Viešai galima registruoti tik klientą, o bibliotekininkui būtinas pakvietimo kodas. Administratoriaus registracija viešai neleidžiama.

Bibliotekos valdymo informacinės sistemos prototipas, sukurtas naudojant C#, ASP.NET Core MVC, HTML, CSS, Bootstrap ir JavaScript.

## Paleidimas

Reikalingas .NET 9 SDK. Išarchyvuokite ZIP į atskirą aplanką.

**Visual Studio.** Pasirinkite **File → Open → Project/Solution** ir atidarykite `BibliotekosValdymoSistema.sln`. Prie paleidimo mygtuko pasirinkite profilį **http** ir spauskite **Ctrl+F5**.

**PowerShell.** Atidarykite išarchyvuoto sprendimo aplanką ir paleiskite:

```powershell
cd WebApplication1
dotnet restore
dotnet run --launch-profile http
```

Atidarykite terminale nurodytą adresą (pagal numatytuosius nustatymus `http://localhost:5260`). Jei Visual Studio rodo `NETSDK1004`, `dotnet restore` atkurs trūkstamą `obj/project.assets.json`. Pradiniame lange galima keisti demonstracinę rolę ir pasirinkti kliento paskyrą.

## Arno dalies demonstravimas

| Rolė | Kur eiti | Ką patikrinti |
| --- | --- | --- |
| Klientas | **Knygų peržiūra** → pasirinkta knyga → **Išsaugoti knygą** | Knyga atsiranda **Asmeniniuose skaitiniuose**. Ten ją galima atidaryti arba pašalinti iš sąrašo. |
| Klientas | **Knygų peržiūra** → pasirinkta knyga → **Peržiūrėti atsiliepimus** | Rodomi tik tos knygos atsiliepimai, jų skaičius ir įvertinimo vidurkis. Galima parašyti ar atnaujinti savo atsiliepimą. |
| Bibliotekininkas | **Išdavimai** → **Grąžinti** | Patvirtinus grąžinimą, įrašas dingsta iš aktyvių išdavimų, kataloge padaugėja laisvų egzempliorių, o kliento istorijoje matoma grąžinimo data. |
| Administratorius | **Klientų profiliai** → **Apriboti profilį** | Pasirinkto kliento profilyje matoma priežastis. Apribotas klientas gali peržiūrėti duomenis ir apmokėti baudą. Atsiliepimų kūrimas, naujų skaitinių išsaugojimas ir rezervacijos mygtukai jam neprieinami. Administratorius gali apribojimą atšaukti. |
| Administratorius ir klientas | **Grąžinimo priminimai** → **Siųsti priminimą** | Pasirinktas klientas gauna priminimą skiltyje **Pranešimai** ir gali pažymėti jį perskaitytu. Priminimas vienam išdavimui kliento paskyroje kuriamas kartą per dieną. |
| Administratorius ir klientas | Administratoriaus darbo vieta → **Priskirti baudą**, tada kliento paskyroje → **Baudos** | Klientas mato sumą ir terminą. Demonstracinis apmokėjimas įrašo sumą, datą, būdą ir valiutą. Pradžioje Austėjos ir Gabijos paskyroms jau priskirta po 2 EUR baudą. |

Greitam kelių rolių bandymui naudokite **Austėjos Petrauskaitės** paskyrą. Ji turi aktyvų „Altorių šešėly“ išdavimą, išsaugotų knygų ir baudą. Priminimą galima nusiųsti prieš grąžinant jos egzempliorių.

Duomenys išlieka paleidus programą iš naujo. Jie laikomi `WebApplication1/App_Data/library-activity.json`. Norint atstatyti demonstracinius duomenis, sustabdžius programą šį failą galima pervadinti. Projektas naudoja demonstracinį rolių pasirinkimą ir mokėjimus. Pradiniai rezervacijų, išdavimo, katalogo administravimo ir kiti komandos prototipo langai skirti demonstracijai.

## Priminimai el. paštu

Priminimai kliento paskyroje veikia iškart. Tikram siuntimui prieš paleidžiant programą nustatykite SMTP serverį ir demonstracinių paskyrų gavėjų adresus. Pavyzdys „PowerShell“ aplinkoje:

```powershell
$env:Email__Host = "smtp.pavyzdys.lt"
$env:Email__Port = "587"
$env:Email__EnableSsl = "true"
$env:Email__From = "biblioteka@pavyzdys.lt"
$env:Email__Username = "biblioteka@pavyzdys.lt"
$env:Email__Password = "<SMTP slaptažodis>"
$env:Email__Recipients__1 = "<Austėjos paskyrai skirtas bandomasis gavėjo adresas>"
dotnet run --launch-profile http
```

Kitų klientų gavėjų raktai `Email__Recipients__2`–`Email__Recipients__5` atitinka pasirinkimo lange pateiktą paskyrų tvarką. Siunčiant naudojami šiuose nustatymuose įvesti adresai. Jei SMTP siuntimas nepavyksta, priminimas išlieka kliento paskyroje, o administratorius gali pakartoti siuntimą.
