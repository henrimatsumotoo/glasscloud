# Como verificar uma mudança

Execute [check.ps1](../check.ps1) a partir do PowerShell. O script compila a solução em Release com avisos tratados como erros e roda xUnit. Em seguida, o Node executa o JavaScript extraído de `WidgetPlayer.cs` com um widget simulado. O primeiro comando com falha encerra a verificação com erro.

| Área alterada | Verificação complementar |
| --- | --- |
| Fila e dados | Testar fila vazia, repetição, importação inválida e restauração de JSON antigo em pasta temporária. |
| Áudio e WebView2 | Tocar uma faixa local, uma online e outra local. Testar busca, pausa perto do fim e avanço automático. Conferir a transição nos dois sentidos com áudio real. |
| Interface | Percorrer os [estados visuais](design.md), incluindo os atalhos e o editor. |
| Desempenho | Repetir o mesmo cenário com a mesma fila, volume e duração. Somar a memória privada do processo e dos descendentes WebView2. Registrar CPU, modo e unidade. |

## Manutenção do fluxo

Ao mudar as instruções, confira a descoberta do `AGENTS.md` e a execução do comando numa cópia descartável. Se um erro se repetir, registre o comando que falha e compare uma alteração mínima nas mesmas condições. Confira também uma falha intencional na cópia para provar que o comando devolve erro. Registre o resultado em [setup.md](setup.md).

Esse procedimento adapta os roteiros [14](https://github.com/soumatheusgomes/vibe-coding-toolkit/blob/7ef68dd7b00ddfc5cd464458855e4ab66dd2128f/docs/prompts/14-harness-evaluation.md) e [15](https://github.com/soumatheusgomes/vibe-coding-toolkit/blob/7ef68dd7b00ddfc5cd464458855e4ab66dd2128f/docs/prompts/15-harness-improvement.md). Para revisar mudanças que afetem dados, delimite o diff, confira a compatibilidade dos arquivos e omita dados pessoais das evidências.
