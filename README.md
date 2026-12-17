# SwapWindows

Utilitário para Windows que mostra uma janela com **um botão por sistema Windows instalado no PC** (dual boot). Ao clicar em um deles, o PC **reinicia direto no Windows escolhido**, sem passar pelo menu de boot e sem `Shift + Reiniciar`.

O mesmo `SwapWindows.exe` roda dentro de qualquer um dos Windows e funciona nos dois sentidos.

```
┌──────────────────────────────────────────┐
│ SwapWindows                          ─ ✕ │
├──────────────────────────────────────────┤
│  Reiniciar e iniciar em:              ⚙  │  ← engrenagem: configurações
│                                          │
│  ┌────────────────────────────────────┐  │
│  │ Windows 11 Trabalho (atual)        │  │  ← desabilitado (você está nele)
│  └────────────────────────────────────┘  │
│  ┌────────────────────────────────────┐  │
│  │ Windows 10 Pessoal                 │  │  ← clique para reiniciar nele
│  └────────────────────────────────────┘  │
│                                          │
│  ☐ Definir como padrão (permanente)      │
└──────────────────────────────────────────┘
```

Ao clicar, aparece a confirmação *"Reiniciar agora e iniciar em: Windows 10 Pessoal? Salve seus arquivos antes de continuar."* (Sim/Não). Só depois do "Sim" o `bcdedit` é executado e o PC reinicia.

## Baixar e executar

1. Abra a aba **[Releases](https://github.com/kauaenrico/swap-windows-boot/releases)** do repositório e baixe o `SwapWindows.exe` da versão mais recente (o SHA256 do arquivo está no texto da Release).
   - Sem nenhuma Release ainda? Na aba **Actions**, abra a execução mais recente do workflow *build* e baixe o artifact **SwapWindows**.
2. Copie o exe para uma pasta em **cada** Windows (ou para uma pasta compartilhada que os dois enxerguem, como uma partição de dados).
3. Dê dois cliques. O **UAC (controle de conta de usuário) aparece sempre**, porque o `bcdedit` exige administrador.
4. Escolha o Windows de destino e confirme.

Requisitos: Windows 10 ou 11 com o .NET Framework 4.8 (já vem instalado; nada para instalar). O exe não faz nenhuma conexão de rede.

### Configurações (engrenagem ⚙)

O botão de engrenagem, no canto superior direito da janela, abre as configurações:

- **Nomes dos botões**: digite um apelido para cada Windows (em branco = usa o nome do BCD). Ao clicar em **Salvar**, os apelidos são gravados no `config.json` ao lado do exe.
- **Redescobrir Windows**: roda a descoberta de novo (`bcdedit`), sem fechar o programa. Útil depois de rodar `bcdboot` para unificar as entradas, ou de renomear/instalar um Windows.
- **Restaurar nomes originais**: limpa os apelidos para voltar aos nomes do BCD (confirme com **Salvar**).

Se a pasta do exe não permitir gravar (por exemplo, um local protegido), o programa avisa e os nomes valem só até fechá-lo.

### Apelidos manuais (`config.json`)

Você também pode criar/editar o `config.json` **ao lado do exe** na mão (há um modelo em [`config.example.json`](config.example.json)):

```json
{
  "aliases": {
    "{11111111-2222-3333-4444-555555555555}": "Windows Trabalho",
    "{66666666-7777-8888-9999-aaaaaaaaaaaa}": "Windows Pessoal"
  }
}
```

O apelido tem prioridade sobre a descrição do BCD. Para descobrir os GUIDs, abra um prompt **como administrador** e rode `bcdedit /enum osloader /v`. Se o arquivo não existir ou estiver inválido, ele é ignorado em silêncio.

## Como funciona

O SwapWindows só chama dois programas do sistema, `bcdedit.exe` e `shutdown.exe`:

| Etapa | Comando |
|---|---|
| Listar os Windows do BCD | `bcdedit /enum osloader /v` |
| Descobrir qual é o atual (GUID real) | `bcdedit /enum {current} /v` |
| Próximo boot (padrão) | `bcdedit /bootsequence {GUID}` e depois `shutdown /r /t 0` |
| Permanente (caixa marcada) | `bcdedit /default {GUID}` e depois `shutdown /r /t 0` |

**`/bootsequence` (próximo boot)** vale só para a próxima inicialização: o PC liga no Windows escolhido e, no boot seguinte, **volta ao padrão de antes**. É o modo padrão do programa.

**`/default` (permanente)** muda o Windows que inicia por padrão. Use a caixa *Definir como padrão (permanente)* quando quiser que a escolha continue valendo nos próximos boots.

> No modo permanente o programa só muda o padrão (`/default`) e reinicia: com mais de uma entrada no BCD, o menu do gerenciador de boot ainda pode aparecer e **esperar o tempo limite** (`timeout`, 30 s por padrão) antes de iniciar o Windows escolhido, ou iniciar na hora se você apertar Enter. O modo padrão (`/bootsequence`) não mostra o menu.

Todo comando tem o **código de saída conferido**. Se o `bcdedit` devolver algo diferente de 0, a mensagem dele aparece em uma caixa de diálogo e **o PC não é reiniciado**. Se o `bcdedit` funcionar mas o `shutdown` falhar, o "próximo boot" recém-definido é desfeito (`bcdedit /deletevalue {bootmgr} bootsequence`) e a mensagem avisa o resultado; no modo permanente ela avisa que o padrão já foi alterado. Se o PC não reiniciar em 20 segundos (por exemplo, um programa bloqueou o desligamento), a janela é liberada de novo. O programa também **nunca executa `bcdboot`**: ele não altera partições EFI nem copia arquivos de boot.

### Fallback de firmware ("via firmware")

Quando cada Windows tem o **seu próprio bootloader em uma partição EFI diferente**, o BCD de um deles enxerga só a si mesmo. Se o BCD atual tiver **apenas uma** entrada de Windows, o SwapWindows consulta o firmware UEFI:

1. Lê `bcdedit /enum firmware /v` e mantém as entradas cuja descrição é **"Windows Boot Manager"**.
2. Descarta a que pertence ao Windows atual (mesma partição EFI de `bcdedit /enum {bootmgr} /v`) e duplicatas (mesmo `device` e `path`).
3. Mostra as demais como botões extras, marcados **"(via firmware)"**.
4. Para elas usa `bcdedit /set "{fwbootmgr}" bootsequence {GUID}`.

Entradas "via firmware" só suportam o **próximo boot**: com a caixa *permanente* marcada, o programa avisa e não faz nada. Em PCs com BIOS legado (sem UEFI) esse passo é simplesmente ignorado.

## Solução de problemas

### O outro Windows não aparece

Aparece a mensagem *"Nenhum outro Windows foi encontrado neste PC"* quando o outro Windows tem o bootloader em **outra partição EFI** e o firmware também não o expõe. A solução é **unificar as entradas**: registrar o outro Windows no BCD do atual com `bcdboot`. O SwapWindows **não faz isso sozinho**; você roda manualmente, uma vez:

1. Descubra a letra da partição do outro Windows no Explorador (ex.: `D:`, com a pasta `D:\Windows`). Se ela não tiver letra, atribua uma no *Gerenciamento de Disco*.
2. Abra o Prompt de Comando **como administrador** e faça um backup do BCD atual:
   ```powershell
   bcdedit /export C:\bcd-backup
   ```
3. Registre o outro Windows (troque `D:` pela letra real):
   ```powershell
   bcdboot D:\Windows
   ```
4. Confira com `bcdedit /enum osloader /v`: devem aparecer as duas entradas. Abra o SwapWindows de novo.

Se a descrição ficar genérica ("Windows 10"), defina nomes melhores no `config.json` (veja *Apelidos opcionais*) ou com `bcdedit /set {GUID} description "Nome novo"`.

### BitLocker

- Alterar o BCD (`bootsequence`/`default`) pode, em alguns PCs com BitLocker + TPM, fazer o Windows pedir a **chave de recuperação** no boot seguinte. Deixe a chave à mão antes de usar.
- O `bcdboot` precisa acessar a partição do outro Windows: se ela estiver bloqueada pelo BitLocker, desbloqueie antes.

### Secure Boot

Os bootloaders do Windows são assinados pela Microsoft, então o **Secure Boot não precisa ser desativado**. Se o firmware recusar uma entrada "via firmware", confirme que a partição EFI do outro Windows está íntegra (`bcdboot` de novo) e que o Secure Boot não foi alterado depois da instalação.

### Aviso do SmartScreen ("O Windows protegeu o computador")

O exe **não é assinado digitalmente**, então o SmartScreen pode avisar. Confira o SHA256 da Release e clique em **Mais informações → Executar assim mesmo**.

### Voltar ao padrão ou desfazer

- Ver qual Windows é o padrão e os GUIDs: `bcdedit /enum all /v` ou `bcdedit /enum osloader /v`.
- Restaurar o Windows padrão (como administrador):
  ```powershell
  bcdedit /default {GUID-do-windows-desejado}
  ```
- Cancelar um "próximo boot" que ficou pendente (se você mudou de ideia antes de reiniciar):
  ```powershell
  bcdedit /deletevalue {bootmgr} bootsequence
  ```
- Voltar ao backup feito antes do `bcdboot`: `bcdedit /import C:\bcd-backup`.

## O que foi testado

### Coberto por testes automatizados (GitHub Actions)

O workflow `.github/workflows/build.yml` compila em `windows-latest` e roda `dotnet test` (xUnit) com saídas de `bcdedit` gravadas em [`tests/fixtures/`](tests/fixtures):

- **Parser (`BcdParser`)**: en-US e pt-BR; 1, 2 e 3 entradas; descrições com acentos; descrição ausente (usa o GUID); bloco sem GUID válido (`{current}` ou sem identificador); saída vazia/nula; ambiente de recuperação (`winpe Yes`); CRLF e LF; saída de firmware com "Windows Boot Manager".
- **Serviço (`BcdService`) com um dublê do processo**: argumentos exatos de `/bootsequence`, `/default` e `/set "{fwbootmgr}" bootsequence`; ordem (bcdedit antes do shutdown); **nenhum reinício quando o bcdedit falha**; mensagem de erro com a saída do comando; fallback de firmware (filtro por "Windows Boot Manager", descarte do boot manager atual e de duplicatas, falha do firmware não é fatal); recusa de GUID inválido.
- **Config, nomes dos botões e decodificação OEM**: prioridade do apelido, `config.json` ausente/inválido, sufixo "(via firmware)", nomes repetidos e acentos em CP850.

### Requer validação manual no hardware

Nada disso pôde ser exercitado sem um dual boot real. **Valide no notebook com os dois Windows:**

- [ ] O exe abre com UAC e lista o **outro** Windows como botão ativo (e o atual desabilitado, com "(atual)").
- [ ] A saída **real** do `bcdedit` em pt-BR (codepage OEM, acentos dos nomes) é lida corretamente. Se algo vier diferente das fixtures, troque o conteúdo dos `.txt` pela saída real e rode os testes.
- [ ] Clicar + confirmar executa `bcdedit /bootsequence` e **reinicia**; no boot seguinte o PC **volta ao padrão**.
- [ ] A caixa *permanente* (`bcdedit /default`) realmente muda o padrão.
- [ ] O funcionamento nos **dois sentidos** (do Windows A para o B e do B para o A).
- [ ] O **fallback de firmware** (entradas "(via firmware)", `bcdedit /set "{fwbootmgr}" bootsequence`), incluindo a heurística que descarta a entrada do Windows atual.
- [ ] Aparência da janela (alinhamento, DPI, escala 125%/150%, vários monitores), a **engrenagem** (renomear, salvar, redescobrir, restaurar nomes), SmartScreen e, se usar, BitLocker.

> Este código foi escrito e revisado por análise estática, sem compilador local: o **primeiro build real é o do CI**. Se o workflow falhar, o log da aba *Actions* mostra o motivo.

## Compilar localmente

No Windows, com o [.NET SDK](https://dotnet.microsoft.com/download) (qualquer versão recente; o alvo é o .NET Framework 4.8, que já vem no Windows 10/11):

```powershell
dotnet build -c Release
dotnet test -c Release --no-build
```

O executável sai em `src/SwapWindows/bin/Release/net48/SwapWindows.exe`. O build usa o pacote `Microsoft.NETFramework.ReferenceAssemblies` só em tempo de build (nada de NuGet em runtime; o exe depende apenas do .NET Framework 4.8).

Para regenerar o ícone: `powershell -ExecutionPolicy Bypass -File tools/New-Icon.ps1`.

Para publicar uma versão: crie e envie uma tag `vX.Y.Z` (`git tag v1.0.0 && git push origin v1.0.0`); o workflow cria a Release com o exe e o SHA256.

## Privacidade e segurança

- Nenhum dado é enviado pela rede e não há telemetria.
- O exe só chama `bcdedit.exe` e `shutdown.exe` (a partir de `System32`), sem shell; qualquer outro programa é recusado no código.
- Os GUIDs são validados antes de montar os argumentos.

## Estrutura

```
src/SwapWindows/          aplicativo (net48, WinForms)
  BcdParser.cs            interpreta a saída do bcdedit (pura, sem UI nem processos)
  BcdService.cs           roda o bcdedit/shutdown atrás de IProcessRunner
  ProcessRunner.cs        executa processos (codepage OEM, sem janela)
  Config.cs, EntryNaming.cs, Program.cs, app.manifest
  MainForm.cs, SettingsForm.cs  janela principal e configurações (engrenagem)
tests/SwapWindows.Tests/  testes xUnit
tests/fixtures/           saídas de exemplo do bcdedit (.txt)
tools/New-Icon.ps1        gera assets/swapwindows.ico
```
