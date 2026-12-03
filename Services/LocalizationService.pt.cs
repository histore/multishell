using System;
using System.Collections.Generic;

namespace MultiShell.Services;

public partial class LocalizationService
{
    internal static readonly Dictionary<string, string> PortugueseStrings = new(StringComparer.OrdinalIgnoreCase)
    {
        // Settings Menu
        ["Settings_Menu_Title"] = "Definições & Sobre",
        ["Settings_App_Theme"] = "Tema da aplicação",
        ["Settings_Terminal_Theme"] = "Tema do terminal",
        ["Settings_Language"] = "Idioma",
        ["Settings_App_FontSize"] = "Tamanho da fonte da app",
        ["Settings_Terminal_FontSize"] = "Tamanho da fonte do terminal",
        ["Settings_Profiles_Title"] = "Perfis de terminal...",
        ["Settings_Help_Title"] = "Ajuda & Atalhos",
        ["Settings_About_Title"] = "Sobre o MultiShell",
        ["Theme_Dark"] = "Escuro",
        ["Theme_Light"] = "Claro",
        ["FontSize_Level_1"] = "Minúsculo (1)",
        ["FontSize_Level_2"] = "Muito pequeno (2)",
        ["FontSize_Level_3"] = "Pequeno (3)",
        ["FontSize_Level_4"] = "Padrão (4)",
        ["FontSize_Level_5"] = "Grande (5)",
        ["FontSize_Level_6"] = "Muito grande (6)",
        ["FontSize_Level_7"] = "Enorme (7)",

        // Toolbar & Tabs
        ["Btn_New_Tab_With_Shell_Tooltip"] = "Novo separador {0} (Ctrl+Shift+T)",
        ["Btn_Select_Shell_Tooltip"] = "Selecionar tipo de terminal",
        ["Shell_PowerShell"] = "PowerShell",
        ["Shell_NuShell"] = "NuShell",
        ["Shell_WSL"] = "WSL (Linux)",
        ["Shell_CMD"] = "Linha de comandos (CMD)",
        ["Btn_Tab_History_Tooltip"] = "Histórico do separador (Ctrl+Shift+H / Ctrl+Shift+L)",
        ["Btn_Tab_History_Text"] = "Histórico",
        ["Btn_Tab_Menu_Tooltip"] = "Visão geral dos separadores (Ctrl+Tab)",
        ["Btn_Tab_Scroll_Left"] = "Deslocar separadores para a esquerda",
        ["Btn_Tab_Scroll_Right"] = "Deslocar separadores para a direita",
        ["Btn_Tab_Close_Tooltip"] = "Fechar separador (Ctrl+Shift+W)",

        // Split Panes (REQ-UI-006)
        ["Pane_Split_Right"] = "Dividir à direita (Alt+Shift+➔ / V)",
        ["Pane_Split_Down"] = "Dividir para baixo (Alt+Shift+⬇ / H)",
        ["Pane_Zoom"] = "Alternar zoom (Alt+Shift+Z)",
        ["Pane_Zoomed_Badge"] = "Maximizado",
        ["Pane_Zoomed_Restore"] = "Clique ou Alt+Shift+Z: restaurar vista dividida",
        ["Pane_Close"] = "Fechar painel (Ctrl+Shift+W)",
        ["Menu_Pane_SplitRight"] = "Dividir painel à direita",
        ["Menu_Pane_SplitDown"] = "Dividir painel para baixo",
        ["Menu_Pane_ToggleZoom"] = "Alternar zoom do painel",

        // Tab Switcher Overlay
        ["Tab_Switcher_Title"] = "SEPARADORES ABERTOS",
        ["Tab_Switcher_Hint_Keyboard"] = "[ Tab ▾  |  Shift+Tab ▴  |  Solte Ctrl para abrir  |  Esc Cancelar ]",
        ["Tab_Switcher_Hint_Click"] = "[ ▲/▼ Navegar  |  Clique/Enter Abrir  |  Esc Fechar ]",
        ["Tab_Switcher_Count"] = "{0} de {1} separadores",

        // Drawer
        ["Drawer_Title"] = "HISTÓRICO",
        ["Drawer_Tab_Commands"] = "Comandos",
        ["Drawer_Tab_Directories"] = "Diretórios",
        ["Drawer_Tab_Global"] = "Global",
        ["Drawer_Search_Commands_Placeholder"] = "Filtrar comandos...",
        ["Drawer_Search_Directories_Placeholder"] = "Filtrar diretórios...",
        ["Drawer_Search_Global_Placeholder"] = "Filtrar todos os comandos e caminhos...",
        ["Drawer_Empty_Commands"] = "Nenhum comando executado neste separador.",
        ["Drawer_Empty_Directories"] = "Nenhum diretório registado neste separador.",
        ["Drawer_Empty_Global"] = "Nenhum comando ou caminho registado.",
        ["Drawer_Hint"] = "[ ▲/▼ Navegar  |  Clique/Shift+Enter Inserir  |  Enter/Clique direito Executar  |  Del Excluir  |  Esc Fechar ]",
        ["Drawer_Item_Delete_Tooltip"] = "Excluir entrada (Del)",

        // Help Modal
        ["Help_Modal_Title"] = "Atalhos de teclado & Utilização",
        ["Help_Section_Navigation"] = "ATALHOS",
        ["Help_Section_Features"] = "FUNCIONALIDADES",
        ["Help_Close_Button"] = "Fechar",
        ["Help_Tab_New"] = "Abrir novo separador PowerShell",
        ["Help_Tab_Dup"] = "Duplicar separador ativo no diretório atual",
        ["Help_Tab_Next_Prev"] = "Selecionar separador seguinte / anterior",
        ["Help_Tab_Cycle_Direct"] = "Mudar diretamente para o separador anterior / seguinte",
        ["Help_Tab_Jump"] = "Saltar diretamente para o separador 1..8 ou último (9)",
        ["Help_Tab_Close"] = "Fechar separador ativo",
        ["Help_Tab_Move"] = "Mover separador ativo para a esquerda / direita",
        ["Help_Term_Newline"] = "Inserir nova linha no terminal sem executar comando",
        ["Help_Zoom_Shortcuts"] = "Aumentar / diminuir / repor tamanho da fonte do terminal (também Ctrl+Roda do rato)",
        ["Help_Scroll_Shortcuts"] = "Deslocar para cima / para baixo no buffer do terminal",
        ["Help_Buffer_Clear"] = "Limpar ecrã e buffer de deslocamento do terminal",
        ["Help_Copy_Paste"] = "Copiar / colar texto sem interrupção de sinal",
        ["Help_Hist_Commands"] = "Alternar histórico de comandos (▲/▼, Enter)",
        ["Help_Hist_Directories"] = "Alternar histórico de diretórios (▲/▼, Enter)",
        ["Help_Hist_Global"] = "Alternar histórico global (▲/▼, Enter)",
        ["Help_Search_Terminal"] = "Abrir/fechar pesquisa no terminal (Ctrl+Shift+F / Ctrl+Shift+F3, Esc)",
        ["Help_Search_Next"] = "Saltar para a próxima ocorrência da pesquisa no terminal",
        ["Help_Pick_File"] = "Selecionar ficheiro e inserir caminho (Ctrl+Shift+O)",
        ["Help_Pick_Folder"] = "Selecionar pasta e inserir caminho (Ctrl+Shift+B)",
        ["Help_Open_Explorer"] = "Abrir explorador de ficheiros na pasta atual (Ctrl+Shift+E)",
        ["Help_Nav_F1"] = "Abrir este diálogo de ajuda (Ctrl+Shift+F1)",
        ["Help_Pane_Cycle"] = "Focar no painel dividido seguinte / anterior",
        ["Help_Pane_Navigate"] = "Navegar entre painéis divididos",
        ["Help_Pane_Resize"] = "Redimensionar o painel dividido ativo",
        ["Help_Nav_Esc"] = "Fechar sobreposição / diálogo ativo e focar no terminal",
        ["Help_Feature_1"] = "• Histórico do separador: Passe o rato na margem esquerda ou prima Ctrl+Shift+H (Comandos) / Ctrl+Shift+L (Diretórios). Clique esquerdo/Shift+Enter para inserir, Enter/clique direito para executar.",
        ["Help_Feature_2"] = "• Arrastar & Largar: Reordene os separadores arrastando com o botão esquerdo do rato.",
        ["Help_Feature_3"] = "• Transbordo de separadores: Botões de deslocamento (‹ ›) e menu rápido (≡ ▾) surgem quando os separadores excedem a janela.",
        ["Help_Feature_4"] = "• Zoom: Ctrl++, Ctrl+-, Ctrl+0 ou Ctrl+Roda do rato para dimensionar dinamicamente a fonte.",
        ["Help_Feature_5"] = "• Persistência: Todos os separadores, diretórios de trabalho e históricos persistem automaticamente entre reinícios.",

        // About Modal
        ["About_Modal_Title"] = "MultiShell",
        ["About_Modal_Subtitle"] = "Espaço de trabalho PowerShell de alto desempenho",
        ["About_Version"] = "Versão:",
        ["About_Framework"] = "Framework:",
        ["About_UI_Terminal"] = "UI & Terminal:",
        ["About_License"] = "Licença:",
        ["About_Font"] = "Tipo de letra do terminal:",
        ["About_Font_Value"] = "FiraCode Nerd Font Mono (OFL-1.1)",
        ["About_Third_Party"] = "Avisos de terceiros:",
        ["About_Third_Party_Value"] = "THIRD_PARTY_NOTICES.md (OFL, MIT)",
        ["About_GitHub"] = "Repositório GitHub:",
        ["About_Built_With"] = "Criado com:",
        ["About_Built_With_Value"] = "Google Gemini & Antigravity",
        ["About_Footer"] = "Criado com os princípios de Clean Architecture & Clean Code.",
        ["About_OK_Button"] = "OK",

        // Profiles Modal
        ["Profiles_Modal_Title"] = "Perfis de terminal",
        ["Profiles_Modal_Subtitle"] = "Configurar perfis de terminal, caminhos, argumentos e adicionar shells personalizadas",
        ["Profiles_Btn_Add"] = "+ Novo perfil",
        ["Profiles_Btn_Edit"] = "Editar",
        ["Profiles_Btn_Delete"] = "Eliminar",
        ["Profiles_Btn_Save"] = "Guardar",
        ["Profiles_Btn_Cancel"] = "Cancelar",
        ["Profiles_Btn_Reset"] = "Repor predefinições",
        ["Profiles_Btn_Browse"] = "Procurar...",
        ["Profiles_Browse_Exe_Title"] = "Selecionar ficheiro executável",
        ["Profiles_Browse_Dir_Title"] = "Selecionar diretório de trabalho",
        ["Dialog_PickFile_Title"] = "Selecionar ficheiro (inserir caminho)",
        ["Dialog_PickFolder_Title"] = "Selecionar pasta (inserir caminho)",
        ["Profiles_Field_Name"] = "Nome do perfil",
        ["Profiles_Field_Path"] = "Caminho do executável",
        ["Profiles_Field_WorkingDir"] = "Diretório de trabalho (predefinição: pasta do utilizador)",
        ["Profiles_Field_Args"] = "Argumentos (opcional)",
        ["Profiles_Field_Icon"] = "Etiqueta (ex. PS, CMD, GIT)",
        ["Profiles_Field_ShellType"] = "Tipo de emulação de shell",
        ["Profiles_Edit_Title"] = "Editar perfil",
        ["Profiles_Create_Title"] = "Criar novo perfil",
        ["Profiles_Default_CustomName"] = "Terminal personalizado",

        // Empty State Welcome Dashboard (REQ-UI-008)
        ["EmptyState_Title"] = "Sem separadores de terminal ativos",
        ["EmptyState_Description"] = "Selecione um perfil de terminal abaixo ou inicie uma nova sessão através de atalhos.",
        ["EmptyState_QuickLaunch"] = "INÍCIO RÁPIDO",
        ["EmptyState_ShortcutsHint"] = "[ Ctrl+T Novo separador  |  Ctrl+Shift+T Menu de perfis  |  Ctrl+Shift+F1 Ajuda ]",

        // Recently Closed Tabs History (REQ-TAB-021)
        ["ClosedTabs_Title"] = "Separadores fechados recentemente",
        ["ClosedTabs_RestoreTooltip"] = "Restaurar separador com histórico",
        ["ClosedTabs_RemoveTooltip"] = "Remover do histórico",
        ["ClosedTabs_ClearAll"] = "Limpar histórico",
        ["ClosedTabs_EmptyStateTitle"] = "Separadores fechados recentemente",

        // In-Terminal Search (REQ-TERM-006)
        ["Search_Terminal_Watermark"] = "Localizar no terminal...",
        ["Search_Terminal_Previous"] = "Correspondência anterior (Shift+Enter)",
        ["Search_Terminal_Next"] = "Próxima correspondência (Enter / Ctrl+Shift+F3)",
        ["Search_Terminal_Close"] = "Fechar pesquisa (Esc)",
        ["Search_Terminal_NoResults"] = "Nenhum resultado",
        ["Search_Terminal_Matches"] = "{0} de {1}",

        // Tab Context Menu & Renaming (REQ-TAB-020, REQ-TAB-026)
        ["Menu_Tab_Rename"] = "Mudar o nome do separador",
        ["Menu_Tab_ResetName"] = "Repor nome do separador",
        ["Menu_Tab_Color"] = "Cor do separador",
        ["Menu_Tab_Duplicate"] = "Duplicar separador",
        ["Menu_Tab_OpenInExplorer"] = "Abrir no explorador de ficheiros",
        ["Menu_Tab_Undock"] = "Destacar para nova janela",
        ["Menu_Tab_DockBack"] = "Reencaixar",
        ["Menu_Tab_Close"] = "Fechar separador",
        ["Menu_Tab_CloseOthers"] = "Fechar outros separadores",
        ["Menu_Tab_CloseRight"] = "Fechar separadores à direita",
        ["Color_Default"] = "Padrão (sem cor)",
        ["Color_Red"] = "Vermelho",
        ["Color_Orange"] = "Laranja",
        ["Color_Yellow"] = "Amarelo",
        ["Color_Green"] = "Verde",
        ["Color_Cyan"] = "Ciano",
        ["Color_Blue"] = "Azul",
        ["Color_Purple"] = "Roxo",
        ["Color_Pink"] = "Rosa",

        // Process Execution & Completion Status (REQ-TERM-012)
        ["Process_Status_Active_Tooltip"] = "O comando está em execução / a emitir dados...",
        ["Process_Status_Waiting_Tooltip"] = "O comando está a aguardar introdução...",
        ["Process_Activity_Active"] = "Ativo",
        ["Process_Activity_Waiting"] = "A aguardar introdução",
        ["Process_Activity_Ready"] = "Pronto",
        ["Process_Activity_Success"] = "Sucesso",
        ["Process_Activity_Failed"] = "Falhou",
        ["Process_Status_Failed_Tooltip"] = "O comando terminou com erro (código de saída: {0}, duração: {1:0.1}s)",
        ["Process_Status_Success_Tooltip"] = "O comando foi concluído com sucesso (duração: {0:0.1}s)",

        // Keyboard Status Bar Indicators
        ["Status_CapsLock_Tooltip"] = "Bloqueio de maiúsculas ativo (Caps Lock)",

        // Status Bar Path Breadcrumbs (REQ-UI-010)
        ["Status_Breadcrumb_Navigate_Tooltip"] = "Mudar para o diretório: {0}",
        ["Status_Breadcrumb_Insert_Tooltip"] = "Inserir caminho: {0}",
        ["Status_Breadcrumb_PickAndNavigate_Tooltip"] = "Selecionar pasta e mudar...",
        ["Status_Breadcrumb_PickAndInsert_Tooltip"] = "Selecionar pasta e inserir caminho...",
        ["Status_Breadcrumb_Disabled_ProcessRunning_Tooltip"] = "Navegação indisponível enquanto um processo está em execução",

        // Multi-Window Title Prefix (REQ-TAB-026)
        ["Window_Secondary_Title_Prefix"] = "[Janela {0} ⧉] ",

        // File Picker Filters & Terminal Lifecycle Notices
        ["Profiles_Browse_Exe_Filter"] = "Executáveis (*.exe, *.cmd, *.bat)",
        ["Terminal_Start_Failed"] = "Falha ao iniciar a sessão do shell.",
        ["Terminal_Process_Exited"] = "[Processo encerrado com código {0}]",
        ["Process_Notification_ExitCode"] = "{0} (Código de saída {1})",

        // Main Window Close Confirmation (REQ-UI-011)
        ["CloseConfirm_Title"] = "Processos ativos em execução",
        ["CloseConfirm_Message_Single"] = "1 separador ainda tem um processo ativo em execução. Fechar o MultiShell irá terminá-lo.",
        ["CloseConfirm_Message_Multiple"] = "{0} separadores ainda têm processos ativos em execução. Fechar o MultiShell irá terminá-los.",
        ["CloseConfirm_Exit_Button"] = "Sair do MultiShell",
        ["CloseConfirm_SwitchTab_Button"] = "Ir para o separador",
        ["CloseConfirm_Cancel_Button"] = "Cancelar"
    };
}
