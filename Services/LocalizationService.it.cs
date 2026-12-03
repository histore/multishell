using System;
using System.Collections.Generic;

namespace MultiShell.Services;

public partial class LocalizationService
{
    internal static readonly Dictionary<string, string> ItalianStrings = new(StringComparer.OrdinalIgnoreCase)
    {
        // Settings Menu
        ["Settings_Menu_Title"] = "Impostazioni & Informazioni",
        ["Settings_App_Theme"] = "Tema applicazione",
        ["Settings_Terminal_Theme"] = "Tema terminale",
        ["Settings_Language"] = "Lingua",
        ["Settings_App_FontSize"] = "Dimensione carattere app",
        ["Settings_Terminal_FontSize"] = "Dimensione carattere terminale",
        ["Settings_Profiles_Title"] = "Profili terminale...",
        ["Settings_Help_Title"] = "Guida & Scorciatoie",
        ["Settings_About_Title"] = "Informazioni su MultiShell",
        ["Theme_Dark"] = "Scuro",
        ["Theme_Light"] = "Chiaro",
        ["FontSize_Level_1"] = "Minuscolo (1)",
        ["FontSize_Level_2"] = "Molto piccolo (2)",
        ["FontSize_Level_3"] = "Piccolo (3)",
        ["FontSize_Level_4"] = "Standard (4)",
        ["FontSize_Level_5"] = "Grande (5)",
        ["FontSize_Level_6"] = "Molto grande (6)",
        ["FontSize_Level_7"] = "Enorme (7)",

        // Toolbar & Tabs
        ["Btn_New_Tab_With_Shell_Tooltip"] = "Nuova scheda {0} (Ctrl+Shift+T)",
        ["Btn_Select_Shell_Tooltip"] = "Seleziona tipo di terminale",
        ["Shell_PowerShell"] = "PowerShell",
        ["Shell_NuShell"] = "NuShell",
        ["Shell_WSL"] = "WSL (Linux)",
        ["Shell_CMD"] = "Prompt dei comandi (CMD)",
        ["Btn_Tab_History_Tooltip"] = "Cronologia scheda (Ctrl+Shift+H / Ctrl+Shift+L)",
        ["Btn_Tab_History_Text"] = "Cronologia",
        ["Btn_Tab_Menu_Tooltip"] = "Panoramica schede (Ctrl+Tab)",
        ["Btn_Tab_Scroll_Left"] = "Scorri schede a sinistra",
        ["Btn_Tab_Scroll_Right"] = "Scorri schede a destra",
        ["Btn_Tab_Close_Tooltip"] = "Chiudi scheda (Ctrl+Shift+W)",

        // Split Panes (REQ-UI-006)
        ["Pane_Split_Right"] = "Dividi a destra (Alt+Shift+➔ / V)",
        ["Pane_Split_Down"] = "Dividi in basso (Alt+Shift+⬇ / H)",
        ["Pane_Zoom"] = "Attiva/disattiva zoom (Alt+Shift+Z)",
        ["Pane_Zoomed_Badge"] = "Ingrandito",
        ["Pane_Zoomed_Restore"] = "Clic o Alt+Shift+Z: ripristina la vista divisa",
        ["Pane_Close"] = "Chiudi pannello (Ctrl+Shift+W)",
        ["Menu_Pane_SplitRight"] = "Dividi pannello a destra",
        ["Menu_Pane_SplitDown"] = "Dividi pannello in basso",
        ["Menu_Pane_ToggleZoom"] = "Attiva/disattiva zoom pannello",

        // Tab Switcher Overlay
        ["Tab_Switcher_Title"] = "SCHEDE APERTE",
        ["Tab_Switcher_Hint_Keyboard"] = "[ Tab ▾  |  Shift+Tab ▴  |  Rilascia Ctrl per aprire  |  Esc Annulla ]",
        ["Tab_Switcher_Hint_Click"] = "[ ▲/▼ Naviga  |  Clic/Invio Apri  |  Esc Chiudi ]",
        ["Tab_Switcher_Count"] = "{0} di {1} schede",

        // Drawer
        ["Drawer_Title"] = "CRONOLOGIA",
        ["Drawer_Tab_Commands"] = "Comandi",
        ["Drawer_Tab_Directories"] = "Directory",
        ["Drawer_Tab_Global"] = "Globale",
        ["Drawer_Search_Commands_Placeholder"] = "Filtra comandi...",
        ["Drawer_Search_Directories_Placeholder"] = "Filtra directory...",
        ["Drawer_Search_Global_Placeholder"] = "Filtra tutti i comandi e percorsi...",
        ["Drawer_Empty_Commands"] = "Nessun comando eseguito in questa scheda.",
        ["Drawer_Empty_Directories"] = "Nessuna directory registrata in questa scheda.",
        ["Drawer_Empty_Global"] = "Nessun comando o percorso registrato.",
        ["Drawer_Hint"] = "[ ▲/▼ Naviga  |  Clic/Shift+Invio Inserisci  |  Invio/Clic destro Esegui  |  Canc Elimina  |  Esc Chiudi ]",
        ["Drawer_Item_Delete_Tooltip"] = "Elimina voce (Canc)",

        // Help Modal
        ["Help_Modal_Title"] = "Scorciatoie da tastiera & Utilizzo",
        ["Help_Section_Navigation"] = "SCORCIATOIE",
        ["Help_Section_Features"] = "FUNZIONALITÀ",
        ["Help_Close_Button"] = "Chiudi",
        ["Help_Tab_New"] = "Apri nuova scheda PowerShell",
        ["Help_Tab_Dup"] = "Duplica scheda attiva nella directory corrente",
        ["Help_Tab_Next_Prev"] = "Seleziona scheda successiva / precedente",
        ["Help_Tab_Cycle_Direct"] = "Passa direttamente alla scheda precedente / successiva",
        ["Help_Tab_Jump"] = "Passa direttamente alla scheda 1..8 o all'ultima (9)",
        ["Help_Tab_Close"] = "Chiudi scheda attiva",
        ["Help_Tab_Move"] = "Sposta scheda attiva a sinistra / destra",
        ["Help_Term_Newline"] = "Inserisci nuova riga nel terminale senza eseguire comando",
        ["Help_Zoom_Shortcuts"] = "Zoom carattere terminale avanti / indietro / reimposta (anche Ctrl+Rotellina)",
        ["Help_Scroll_Shortcuts"] = "Scorri in alto / in basso nel buffer del terminale",
        ["Help_Buffer_Clear"] = "Cancella schermo e buffer di scorrimento del terminale",
        ["Help_Copy_Paste"] = "Copia / incolla testo senza interruzione del segnale",
        ["Help_Hist_Commands"] = "Attiva cronologia comandi (▲/▼, Invio)",
        ["Help_Hist_Directories"] = "Attiva cronologia directory (▲/▼, Invio)",
        ["Help_Hist_Global"] = "Attiva cronologia globale (▲/▼, Invio)",
        ["Help_Search_Terminal"] = "Apri/chiudi ricerca nel terminale (Ctrl+Shift+F / Ctrl+Shift+F3, Esc)",
        ["Help_Search_Next"] = "Vai al risultato di ricerca successivo nel terminale",
        ["Help_Pick_File"] = "Seleziona file e inserisci percorso (Ctrl+Shift+O)",
        ["Help_Pick_Folder"] = "Seleziona cartella e inserisci percorso (Ctrl+Shift+B)",
        ["Help_Open_Explorer"] = "Apri esplora file nella cartella corrente (Ctrl+Shift+E)",
        ["Help_Nav_F1"] = "Apri questa finestra di guida (Ctrl+Shift+F1)",
        ["Help_Pane_Cycle"] = "Attiva il riquadro diviso successivo / precedente",
        ["Help_Pane_Navigate"] = "Naviga tra i riquadri divisi",
        ["Help_Pane_Resize"] = "Ridimensiona il riquadro diviso attivo",
        ["Help_Nav_Esc"] = "Chiudi finestra / dialogo attivo e focalizza il terminale",
        ["Help_Feature_1"] = "• Cronologia scheda: Passa il mouse sul bordo sinistro o premi Ctrl+Shift+H (Comandi) / Ctrl+Shift+L (Directory). Clic sinistro/Shift+Invio per inserire, Invio/clic destro per eseguire.",
        ["Help_Feature_2"] = "• Trascina & Rilascia: Riordina le schede trascinandole con il tasto sinistro del mouse.",
        ["Help_Feature_3"] = "• Schede in eccesso: I pulsanti di scorrimento (‹ ›) e il menu rapido (≡ ▾) appaiono quando le schede superano la finestra.",
        ["Help_Feature_4"] = "• Zoom: Ctrl++, Ctrl+-, Ctrl+0 o Ctrl+Rotellina per ridimensionare dinamicamente il carattere.",
        ["Help_Feature_5"] = "• Persistenza: Tutte le schede, directory di lavoro e cronologie persistono automaticamente tra i riavvii.",

        // About Modal
        ["About_Modal_Title"] = "MultiShell",
        ["About_Modal_Subtitle"] = "Ambiente di lavoro PowerShell ad alte prestazioni",
        ["About_Version"] = "Versione:",
        ["About_Framework"] = "Framework:",
        ["About_UI_Terminal"] = "UI & Terminale:",
        ["About_License"] = "Licenza:",
        ["About_Font"] = "Carattere del terminale:",
        ["About_Font_Value"] = "FiraCode Nerd Font Mono (OFL-1.1)",
        ["About_Third_Party"] = "Note di terze parti:",
        ["About_Third_Party_Value"] = "THIRD_PARTY_NOTICES.md (OFL, MIT)",
        ["About_GitHub"] = "Repository GitHub:",
        ["About_Built_With"] = "Creato con:",
        ["About_Built_With_Value"] = "Google Gemini & Antigravity",
        ["About_Footer"] = "Progettato secondo i principi di Clean Architecture & Clean Code.",
        ["About_OK_Button"] = "OK",

        // Profiles Modal
        ["Profiles_Modal_Title"] = "Profili terminale",
        ["Profiles_Modal_Subtitle"] = "Configura profili terminale, percorsi, argomenti e aggiungi shell personalizzate",
        ["Profiles_Btn_Add"] = "+ Nuovo profilo",
        ["Profiles_Btn_Edit"] = "Modifica",
        ["Profiles_Btn_Delete"] = "Elimina",
        ["Profiles_Btn_Save"] = "Salva",
        ["Profiles_Btn_Cancel"] = "Annulla",
        ["Profiles_Btn_Reset"] = "Ripristina predefiniti",
        ["Profiles_Btn_Browse"] = "Sfoglia...",
        ["Profiles_Browse_Exe_Title"] = "Seleziona file eseguibile",
        ["Profiles_Browse_Dir_Title"] = "Seleziona directory di lavoro",
        ["Dialog_PickFile_Title"] = "Seleziona file (inserisci percorso)",
        ["Dialog_PickFolder_Title"] = "Seleziona cartella (inserisci percorso)",
        ["Profiles_Field_Name"] = "Nome profilo",
        ["Profiles_Field_Path"] = "Percorso eseguibile",
        ["Profiles_Field_WorkingDir"] = "Directory di lavoro (predefinita: cartella utente)",
        ["Profiles_Field_Args"] = "Argomenti (facoltativo)",
        ["Profiles_Field_Icon"] = "Etichetta badge (es. PS, CMD, GIT)",
        ["Profiles_Field_ShellType"] = "Tipo di emulazione shell",
        ["Profiles_Edit_Title"] = "Modifica profilo",
        ["Profiles_Create_Title"] = "Crea nuovo profilo",
        ["Profiles_Default_CustomName"] = "Terminale personalizzato",

        // Empty State Welcome Dashboard (REQ-UI-008)
        ["EmptyState_Title"] = "Nessuna scheda terminale attiva",
        ["EmptyState_Description"] = "Seleziona un profilo terminale in basso o avvia una nuova sessione con le scorciatoie.",
        ["EmptyState_QuickLaunch"] = "AVVIO RAPIDO",
        ["EmptyState_ShortcutsHint"] = "[ Ctrl+T Nuova scheda  |  Ctrl+Shift+T Menu profili  |  Ctrl+Shift+F1 Guida ]",

        // Recently Closed Tabs History (REQ-TAB-021)
        ["ClosedTabs_Title"] = "Schede chiuse di recente",
        ["ClosedTabs_RestoreTooltip"] = "Ripristina scheda con cronologia",
        ["ClosedTabs_RemoveTooltip"] = "Rimuovi dalla cronologia",
        ["ClosedTabs_ClearAll"] = "Cancella cronologia",
        ["ClosedTabs_EmptyStateTitle"] = "Schede chiuse di recente",

        // In-Terminal Search (REQ-TERM-006)
        ["Search_Terminal_Watermark"] = "Cerca nel terminale...",
        ["Search_Terminal_Previous"] = "Corrispondenza precedente (Shift+Invio)",
        ["Search_Terminal_Next"] = "Corrispondenza successiva (Invio / Ctrl+Shift+F3)",
        ["Search_Terminal_Close"] = "Chiudi ricerca (Esc)",
        ["Search_Terminal_NoResults"] = "Nessun risultato",
        ["Search_Terminal_Matches"] = "{0} di {1}",

        // Tab Context Menu & Renaming (REQ-TAB-020, REQ-TAB-026)
        ["Menu_Tab_Rename"] = "Rinomina scheda",
        ["Menu_Tab_ResetName"] = "Ripristina nome scheda",
        ["Menu_Tab_Color"] = "Colore scheda",
        ["Menu_Tab_Duplicate"] = "Duplica scheda",
        ["Menu_Tab_OpenInExplorer"] = "Apri in Esplora file",
        ["Menu_Tab_Undock"] = "Separa in una nuova finestra",
        ["Menu_Tab_DockBack"] = "Riaggancia",
        ["Menu_Tab_Close"] = "Chiudi scheda",
        ["Menu_Tab_CloseOthers"] = "Chiudi altre schede",
        ["Menu_Tab_CloseRight"] = "Chiudi schede a destra",
        ["Color_Default"] = "Predefinito (nessun colore)",
        ["Color_Red"] = "Rosso",
        ["Color_Orange"] = "Arancione",
        ["Color_Yellow"] = "Giallo",
        ["Color_Green"] = "Verde",
        ["Color_Cyan"] = "Ciano",
        ["Color_Blue"] = "Blu",
        ["Color_Purple"] = "Viola",
        ["Color_Pink"] = "Rosa",

        // Process Execution & Completion Status (REQ-TERM-012)
        ["Process_Status_Active_Tooltip"] = "Il comando è in esecuzione / sta emettendo dati...",
        ["Process_Status_Waiting_Tooltip"] = "Il comando è in attesa di input...",
        ["Process_Activity_Active"] = "Attivo",
        ["Process_Activity_Waiting"] = "In attesa di input",
        ["Process_Activity_Ready"] = "Pronto",
        ["Process_Activity_Success"] = "Completato",
        ["Process_Activity_Failed"] = "Non riuscito",
        ["Process_Status_Failed_Tooltip"] = "Il comando è terminato con errore (codice di uscita: {0}, durata: {1:0.1}s)",
        ["Process_Status_Success_Tooltip"] = "Il comando è stato completato con successo (durata: {0:0.1}s)",

        // Keyboard Status Bar Indicators
        ["Status_CapsLock_Tooltip"] = "Blocco maiuscole attivo (Caps Lock)",

        // Status Bar Path Breadcrumbs (REQ-UI-010)
        ["Status_Breadcrumb_Navigate_Tooltip"] = "Passa alla directory: {0}",
        ["Status_Breadcrumb_Insert_Tooltip"] = "Inserisci percorso: {0}",
        ["Status_Breadcrumb_PickAndNavigate_Tooltip"] = "Seleziona cartella e passa...",
        ["Status_Breadcrumb_PickAndInsert_Tooltip"] = "Seleziona cartella e inserisci percorso...",
        ["Status_Breadcrumb_Disabled_ProcessRunning_Tooltip"] = "Navigazione non disponibile durante l'esecuzione di un processo",

        // Multi-Window Title Prefix (REQ-TAB-026)
        ["Window_Secondary_Title_Prefix"] = "[Finestra {0} ⧉] ",

        // File Picker Filters & Terminal Lifecycle Notices
        ["Profiles_Browse_Exe_Filter"] = "Eseguibili (*.exe, *.cmd, *.bat)",
        ["Terminal_Start_Failed"] = "Impossibile avviare la sessione shell.",
        ["Terminal_Process_Exited"] = "[Processo terminato con codice {0}]",
        ["Process_Notification_ExitCode"] = "{0} (Codice di uscita {1})",

        // Main Window Close Confirmation (REQ-UI-011)
        ["CloseConfirm_Title"] = "Processi attivi in esecuzione",
        ["CloseConfirm_Message_Single"] = "1 scheda ha ancora un processo attivo in esecuzione. Chiudendo MultiShell verrà terminato.",
        ["CloseConfirm_Message_Multiple"] = "{0} schede hanno ancora processi attivi in esecuzione. Chiudendo MultiShell verranno terminati.",
        ["CloseConfirm_Exit_Button"] = "Esci da MultiShell",
        ["CloseConfirm_SwitchTab_Button"] = "Vai alla scheda",
        ["CloseConfirm_Cancel_Button"] = "Annulla"
    };
}
