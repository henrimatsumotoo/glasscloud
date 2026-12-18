# Vibe Coding Toolkit no GlassCloud

Em 17/12/2026, adaptei o [roteiro 12 para projetos existentes](https://github.com/soumatheusgomes/vibe-coding-toolkit/blob/7ef68dd7b00ddfc5cd464458855e4ab66dd2128f/docs/prompts/12-existing-project-setup.md) da revisão `7ef68dd` ao GlassCloud. A base local era `33a606c` com mudanças visuais e um executável já atualizado.

## Como usar

Abra a pasta que contém `GlassCloud.sln` em uma nova sessão do Codex. O cliente descobre [AGENTS.md](../AGENTS.md) na raiz. O arquivo aponta para [produto](../PRODUCT.md), [arquitetura](architecture.md), [design](design.md), [ambiente](onboarding.md) e [verificação](quality.md). O [README](../README.md) reúne os comandos de uso e distribuição. [CLAUDE.md](../CLAUDE.md) importa as mesmas instruções.

Exemplo de pedido para uma tarefa de manutenção

> Confira se o avanço automático ocorre uma única vez após uma pausa perto do fim. Reproduza o caso com o widget simulado, corrija uma falha se houver e execute a verificação do projeto.

## Decisões por ferramenta

| Guias do [catálogo](https://github.com/soumatheusgomes/vibe-coding-toolkit/tree/7ef68dd7b00ddfc5cd464458855e4ab66dd2128f/docs/tools) | Aplicação local e evidência |
| --- | --- |
| 01–05 · Superpowers, delegação, RTK, Ponytail e Caveman | Ponytail ativo na sessão. Planejamento proporcional, comunicação em português e verificações diretas. Superpowers, RTK e Caveman indisponíveis na sessão. Para tarefas independentes, delegar apenas quando solicitado e permitido. |
| 06 · Qualidade | MSBuild, xUnit e Node em [check.ps1](../check.ps1). O JavaScript do widget fica incorporado em C#. O pacote npm em Motion serve ao vídeo. |
| 07–10 · Grafo, memória e hooks | Documentação versionada e busca no código para este repositório pequeno. Graphify ausente. Sem necessidade de cofre, sincronização externa ou hooks para o comando manual. |
| 11–16 · Navegador, Context7, skills e Codex | Codex reconheceu as instruções. Context7 indisponível, consulte a [documentação oficial](https://developers.openai.com/codex/guides/agents-md/). Playwright pertence ao estudo em Motion. DevTools, agent-browser, ferramentas de autoria e skills Vercel ficam fora do fluxo WPF. A ponte do Claude recebeu apenas conferência estática. |
| 17–22 · Integrações específicas | O aplicativo usa WPF e JSON local. Next.js, PostgreSQL e shadcn não se aplicam. O projeto não tem workflow do GitHub Actions ou integração com Sentry. Revisão local das alterações e dos contratos afetados. |
| 23 · Harness2 | Comparação local inspirada no método, com cópia de teste e o cliente atual. O framework e seus benchmarks oficiais ficaram fora da execução. |

## Evidência e manutenção

Com Codex CLI `0.178.0-alpha.5`, a saída de `codex debug prompt-input` continha a instrução de conferir os estados visuais. Esse teste verifica a descoberta pelo CLI. A abertura de outra sessão gráfica e o carregamento pelo Claude continuam sem teste.

Na cópia temporária dos fontes, o comando antigo `dotnet test GlassCloud.sln -c Release` falhou por encontrar apenas o runtime no PATH. Nas mesmas condições, `.\check.ps1` localizou o SDK 8.0.428 do usuário, compilou e passou em 120 testes xUnit e cinco do Node 26.15.0. Um teste JavaScript propositalmente inválido, adicionado só à cópia, produziu código de saída 1. A verificação também passou no projeto real. A reprodução online ao vivo fica para a validação de mudanças no player.

Para atualizar, compare a revisão registrada com o [roteiro atual](https://github.com/soumatheusgomes/vibe-coding-toolkit/blob/main/docs/prompts/12-existing-project-setup.md). Revise o que mudou no catálogo, aproveite as personalizações existentes e repita os casos afetados conforme o [guia de qualidade](quality.md). Atualize a revisão e as evidências após verificar o resultado.
