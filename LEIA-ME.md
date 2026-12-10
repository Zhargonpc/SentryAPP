# Painel do PC (Sentry HUD)

Contém:
- `PainelPC/`  programa do PC (C#): lê os sensores, serve o painel e roda na bandeja do Windows.
- `android/`   app do celular (Java): abre o painel em tela cheia, sempre ligado.
- `.github/workflows/build.yml`  compila os dois na nuvem (GitHub Actions).

## Gerar o .exe e o .apk
1. Crie uma conta e um repositório novo e vazio no GitHub (pode ser privado).
2. Envie TODO o conteúdo desta pasta para o repositório, incluindo a pasta oculta `.github`.
   (Se o envio pelo site ignorar a `.github`, use "Add file > Create new file", digite
   `.github/workflows/build.yml` como nome e cole o conteúdo do arquivo.)
3. Abra a aba **Actions**, espere o "Build" ficar verde (uns 5 a 10 minutos).
   Se ficar vermelho, abra a execução, copie a mensagem de erro e me envie.
4. Na execução concluída, em **Artifacts**, baixe `PainelPC-exe` e `SentryHUD-apk`.

## Usar
- PC: abra o `PainelPC.exe` (pede permissão de administrador). Ícone na bandeja ao lado do relógio.
  Clique com o botão direito para ver o endereço do celular e ativar "Iniciar com o Windows".
- Celular: instale o APK (permita "instalar apps de fontes desconhecidas"), abra, toque em
  "Buscar PC na rede" (ou digite o IP). Segure o dedo na tela para trocar o endereço depois.

## Observações
- A leitura de CPU/placa-mãe com a LibreHardwareMonitorLib 0.9.x usa o driver PawnIO.
  Se as temperaturas da CPU vierem vazias, instale-o: `winget install PawnIO.PawnIO`.
- Para o hotspot, deixe o HWiNFO aberto com o sensor em "Report value in Gadget".
- Para FPS/jogo, deixe o MSI Afterburner/RTSS aberto.
- Painel de depuração: acrescente `?debug` ao endereço do painel.
