# GlassCloud

O GlassCloud reúne arquivos locais e links do SoundCloud em uma fila no Windows. Quem ouve música enquanto usa outros aplicativos pode alternar entre biblioteca, miniplayer e ilha.

## Critérios de aceitação

- Uma faixa local continua disponível sem internet enquanto o arquivo original estiver acessível. Editar título, artista e capa altera os dados da biblioteca.
- Adicionar um link válido preserva a reprodução em curso. Um erro de importação mantém a fila utilizável.
- O fim de uma faixa avança uma vez, respeitando repetição e ordem aleatória. Uma pausa manual perto do fim mantém a seleção.
- Trocar o tamanho do player preserva a música, o volume e a posição. Apenas uma superfície fica visível ao terminar a transição.
- Limpar a fila preserva favoritas. Ao reabrir, o player restaura preferências e seleção em pausa.

Os [atalhos e formatos](README.md) e os [procedimentos de teste](docs/quality.md) detalham esses fluxos.
