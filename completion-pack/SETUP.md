# Indigestible Hero — Pacote de Conclusão (como deixar o jogo jogável)

Este pacote transforma o repositório atual (só código + fases em XML) em um
jogo que abre, mostra menu, corre, coleta moedas, morre, mostra game over e
reinicia — no editor e no celular.

Pré-requisitos: Unity **2022.3 LTS** com o template **Universal Render
Pipeline (URP)**, módulo **Android Build Support** e pacote **TextMeshPro**
(o Unity pede para importar o TMP Essentials ao abrir o projeto — importe).

> Atenção: nada aqui foi testado dentro do Unity real (não há Unity neste
> ambiente). O código foi revisado contra os scripts originais, mas rode
> o checklist abaixo no editor e corrija o que o console apontar.

---

## 1. O que estava faltando e por quê (lista P0)

| # | Faltava | Por que impedia o jogo |
|---|---------|------------------------|
| P0-1 | Cena (`Main.unity`) | Não havia nenhuma cena: nada para abrir e dar Play. |
| P0-2 | Os 16 prefabs | O `ChunkManager` faz `Resources.Load("Prefabs/...")` e, sem eles, criava cubos soltos na cena. |
| P0-3 | Chão (`Floor`) | Os chunks só geram obstáculos e moedas. Sem chão, o `CharacterController` cai no vazio e o jogador morre sem ver nada. |
| P0-4 | Menu principal | O `GameManager` começa em `Menu`, mas não existia nenhuma tela de menu nem botão Jogar. |
| P0-5 | Save / recorde | Não havia `PlayerPrefs` em lugar nenhum: recorde e moedas sumiam ao fechar o jogo. |
| P0-6 | Pausa na UI | `PauseGame()` existia, mas não havia botão nem tela de pausa. |
| P0-7 | Tags `Coin` / `Obstacle` | O código usa essas tags, mas elas não existiam no projeto. |
| P0-8 | `AnimatorController` do jogador | O `PlayerController` exige `Animator`, mas não havia controller nem parâmetros (`Jump`, `Slide`, `Dead`, `ComicDeathIndex`). |
| P0-9 | Contador de moedas no HUD | A moeda era registrada, mas o texto do HUD nunca era atualizado: ficava sempre em 0. |
| P0-10 | `RegisterMissedCoin` / `RegisterDodge` sem uso | O DDA calculava a dificuldade com moedas perdidas e desvios sempre em 0. |

Bugs corrigidos junto (ver cabeçalho de cada arquivo em `Patched/`):

- **Velocidade do DDA inalcançável:** era `5 + (tier-1)*0,5` — máximo real de
  7 m/s, e o teto de 18 m/s do README nunca acontecia. Agora o passo é
  3,25 m/s (ou calculado de `maxSpeed`), e o tier 5 chega a 18 m/s.
- **Restart com referências podres:** o `GameManager` é `DontDestroyOnLoad`
  e o `RestartGame()` recarregava a cena sem destruí-lo — o novo
  `GameManager` se autodestruía no `Awake` e as referências do antigo
  apontavam para objetos destruídos. Agora o singleton é destruído com
  `DestroyImmediate` antes do `LoadScene`, e o restart volta jogando direto.
- **`SetTrigger` sem Animator:** o `PlayerController` chamava
  `_anim.SetTrigger` sem checar nada. Agora há proteção null-safe e por
  parâmetro existente.
- **`Resources.Load` por objeto:** cada objeto de cada chunk recarregava o
  prefab do disco. Agora há cache em `Dictionary`.
- **Cubo placeholder vazando:** o fallback criava um cubo solto na cena.
  Agora existe um único cubo reserva, desativado.

---

## 2. Arquivos do pacote

```
completion-pack/
├── SETUP.md                          ← este arquivo
└── Assets/
    └── Scripts/
        ├── SaveManager.cs            ← NOVO: save com PlayerPrefs
        ├── MainMenuManager.cs        ← NOVO: menu principal
        ├── Editor/
        │   ├── PrefabBuilder.cs      ← NOVO: cria tags, materiais e os 18 prefabs
        │   └── SceneBuilder.cs       ← NOVO: cria a cena Main.unity completa
        └── Patched/                  ← cópias corrigidas (substituem os originais)
            ├── GameManager.cs
            ├── VariableManager.cs
            ├── PlayerController.cs
            ├── ChunkManager.cs
            └── HUDManager.cs
```

O que cada script novo faz:

- **SaveManager** — estático, `PlayerPrefs` com prefixo `IH_`: `BestDistance`,
  `BestCoins`, `TotalCoins` (banco de moedas entre partidas), `TotalRuns`,
  `TotalDistance`. `RecordRun(distancia, moedas)` atualiza tudo e retorna
  se bateu recorde; `ResetAll()` apaga o progresso.
- **MainMenuManager** — menu principal: botão Jogar, recorde, total de
  moedas e botão de apagar progresso. Funciona mesmo sem `GameManager`
  (registra erro, não trava). Não depende do `HUDManager`, então compila
  antes mesmo dos scripts `Patched`.
- **PrefabBuilder** — menu `Indigestible Hero > Build Playable Game`: cria
  as tags, os materiais (shader `ToonLit` se existir, senão URP/Lit), os
  16 prefabs do README, o `Floor` e o `Player` (milho com
  `CharacterController`, `Animator`, `PlayerController`,
  `ComicDeathHandler` e `AudioSource`).
- **SceneBuilder** — menu `Indigestible Hero > Build Main Scene`: cria
  `Assets/Scenes/Main.unity` com câmera, luz, chão inicial, `_GameManager`,
  `_ChunkManager`, `Player` e o HUD Canvas completo (HUD, game over,
  pausa e menu). Liga as referências e adiciona a cena às Build Settings.

---

## 3. Ordem exata de instalação

Faça os passos **nesta ordem**, dentro de um projeto Unity novo (template URP)
com a pasta `Assets/` do repositório já copiada para dentro dele:

### Passo 1 — Copiar os scripts novos

Copie para o projeto (mantendo as pastas):

- `Assets/Scripts/SaveManager.cs` → `Assets/Scripts/SaveManager.cs`
- `Assets/Scripts/MainMenuManager.cs` → `Assets/Scripts/MainMenuManager.cs`
- `Assets/Scripts/Editor/PrefabBuilder.cs` → `Assets/Scripts/Editor/PrefabBuilder.cs`
- `Assets/Scripts/Editor/SceneBuilder.cs` → `Assets/Scripts/Editor/SceneBuilder.cs`

Não copie nada da pasta `Patched/` ainda.

### Passo 2 — Rodar o PrefabBuilder

No Unity: menu **`Indigestible Hero > Build Playable Game`**.

Confira no console: tags criadas, 18 prefabs em
`Assets/Resources/Prefabs/` (16 do README + `Floor` + `Player`) e materiais
em `Assets/Materials/`. Se o shader `ToonLit` não for encontrado, ele usa
URP/Lit e avisa — confira depois se o `ToonLit.shader` está no projeto.

### Passo 3 — Rodar o SceneBuilder

No Unity: menu **`Indigestible Hero > Build Main Scene`**.

Ele cria `Assets/Scenes/Main.unity`, liga as referências e adiciona a cena
às Build Settings. É normal aparecerem avisos de campos de menu/pausa não
encontrados neste passo: esses campos só existem nos scripts corrigidos.

### Passo 4 — Substituir os scripts Patched

Copie os 5 arquivos de `Assets/Scripts/Patched/` **por cima** dos originais
em `Assets/Scripts/` (faça backup dos originais antes, se quiser comparar).
**Substitua os 5 juntos** — o `GameManager` corrigido chama métodos que só
existem no `HUDManager` corrigido, e vice-versa.

Depois de substituir, **rode o SceneBuilder novamente**
(`Indigestible Hero > Build Main Scene`) para ligar as referências novas de
menu e pausa que o passo 3 não conseguiu ligar. Se você preferir, pode
inverter os passos 3 e 4: substituir os `Patched` antes do `SceneBuilder`
dispensa essa segunda execução.

### Passo 5 — Abrir Main e dar Play

Abra `Assets/Scenes/Main.unity` e aperte **Play**. O menu principal deve
aparecer. Aperte **Jogar**.

---

## 4. Como testar

### No editor (teclado)

| Ação | Tecla |
|------|-------|
| Trocar de pista | `A` / `D` ou setas `←` / `→` |
| Pular | `Espaço` ou `W` |
| Deslizar | `S` ou `Ctrl` |
| Pausar | botão `II` no canto superior direito do HUD |

### No celular (toque)

| Ação | Gesto |
|------|-------|
| Trocar de pista | swipe para esquerda / direita |
| Pular | swipe para cima |
| Deslizar | swipe para baixo |

Para testar no celular: `File > Build Settings > Android`, com o celular
em modo desenvolvedor e depuração USB ligada, ou gere o APK
(`Build`) e instale. A orientação está como paisagem no README
(`Landscape Left`); confira em `Edit > Project Settings > Player`.

---

## 5. Checklist de teste

Marque um por um no editor antes de considerar o jogo pronto:

- [ ] O menu aparece ao dar Play (título, recorde 0m, 0 moedas, botão Jogar).
- [ ] Apertar Jogar esconde o menu e o milho começa a correr.
- [ ] O milho corre sem cair no vazio (há chão do início até os chunks).
- [ ] As moedas somam no contador do HUD ao passar por elas.
- [ ] Bater num obstáculo dispara a morte cômica (frase na tela) e o game over.
- [ ] O game over mostra distância, moedas e recorde; na primeira morte com
      distância > 0 aparece "🎉 Novo recorde!".
- [ ] O botão "Jogar novamente" reinicia jogando direto, sem travar e sem
      o milho parado.
- [ ] O botão de pausa pausa o jogo e o "Continuar" retoma.
- [ ] O bioma troca aos 150m (Estômago), 350m (Intestino Delgado),
      600m (Intestino Grosso) e 900m, com o nome do bioma na tela.
- [ ] Fechar e abrir o jogo mantém o recorde e o total de moedas.
- [ ] O botão "Apagar progresso" zera recorde e moedas.
- [ ] A velocidade aumenta com o tempo (o DDA sobe de tier; dá para ver no
      console as mensagens `[DDA] Tier changed`).

Se algum item falhar, veja o console do Unity: os scripts deste pacote
registram erros e avisos com os prefixos `[PrefabBuilder]`,
`[SceneBuilder]`, `[ChunkManager]`, `[GameManager]`, `[MainMenu]` e
`[SaveManager]`.

---

## 6. O que ficou para depois (não está neste pacote)

- **Monetização:** anúncios (recompensa para reviver / dobrar moedas),
  compra para remover anúncios, loja de skins do milho gastando as moedas
  acumuladas (`SaveManager.TotalCoins` já existe para isso).
- **Sons e música:** só há suporte a sons de morte (`ComicDeathHandler`
  tem `deathSounds`, mas nenhum clipe vem no pacote). Falta música e
  efeitos de moeda, pulo e deslize.
- **Ranking / missões:** recorde local existe; falta ranking online,
  missões diárias e conquistas.
- **Visual final:** os prefabs são primitivas (cubo, esfera, cilindro).
  Troque os modelos mantendo os mesmos nomes, tags e colliders.
- **Animação:** o `AnimatorController` do jogador é vazio (só tem os
  parâmetros). O milho se move sem animar; adicione clips e transições
  depois, sem mudar o código.
- **Moeda girando:** as moedas não giram nem flutuam; dá para adicionar
  depois com um script simples de rotação no prefab `Coin`.
- **DDA:** o desvio é contado quando o obstáculo sai da tela sem colisão
  (aproximação honesta, mas generosa: desviar de pista também conta).
  `VillusLow` e `PeristalsisRing` têm comportamentos próprios de
  deslize/pulo descritos no `PrefabBuilder`.

---

## 7. Limitações conhecidas deste pacote

1. Não foi testado dentro do Unity real — revise o console na primeira
   execução e ajuste o que aparecer.
2. Os prefabs são placeholders visuais; o jogo fica jogável, mas feio.
3. O `GameManager` continua `DontDestroyOnLoad`; o restart destrói o
   antigo com `DestroyImmediate` antes de recarregar (ver cabeçalho do
   `GameManager.cs` corrigido para o motivo).
4. O `SceneBuilder` recria a cena do zero a cada execução — não edite a
   cena à mão antes de rodar o passo 4, ou refaça as edições depois.
5. Textos do HUD usam a fonte padrão do TextMeshPro; se o TMP Essentials
   não estiver importado, importe-o e rode o `SceneBuilder` novamente.
