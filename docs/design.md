# Interface do GlassCloud

Use [App.xaml](../GlassCloud/App.xaml) para os estilos compartilhados, [MainWindow.xaml](../GlassCloud/MainWindow.xaml) para o player e [TrackEditor.xaml](../GlassCloud/TrackEditor.xaml) para o editor.

- Preserve a fonte Geist, os ícones Segoe e o contraste do texto sobre fundo escuro. Reserve o acabamento translúcido com reflexos para barras e botões. Use `ControlGlass`, `ControlRim` e `ActiveGlass`. Em barras de progresso e volume, use `RailGlass` e `RailLight`.
- Na barra de título, aplique o vidro somente aos botões. O título e a logo ficam diretamente sobre o fundo da janela.
- Na janela principal, deixe os cinco controles de reprodução com ícones sem fundo ou borda. Indique aleatório e repetição ativos pela cor do ícone.
- Confira foco por teclado, estado desabilitado, seleção, títulos longos e faixa sem capa. Mantenha os controles identificáveis por teclado e leitor de tela.
- Verifique biblioteca a 960 × 660 e maximizada, pop-out e ilha. Observe a entrada e a saída durante a reprodução. Procure piscadas, cantos quadrados no desfoque, sobreposição e cortes.
- Reutilize as molas e o relógio de animação do aplicativo. O estudo em `Motion/` é uma referência visual independente.
