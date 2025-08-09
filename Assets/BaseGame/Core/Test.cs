using BaseGame.Core.Settings;
using UnityEngine;

namespace BaseGame.Core
{
    public class Test: MonoBehaviour
    {
        private SettingsService _settings;
        
        public void Start()
        {
            _settings = new JsonFileSettingsService();

            _settings.Subscribe<float>("volume", OnVolumeChanged);
            _settings.Load(); 
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space))
                _settings.Set("Resolution", new Vector2Int(1920, 1080));
            if (Input.GetKeyDown(KeyCode.R))
                _settings.Save();
        }
        
        private void OnVolumeChanged(float volume)
        {
            AudioListener.volume = volume;
            Debug.Log($"Volume set to {volume}");
        }

        private void OnDestroy()
        {
            _settings.Unsubscribe<float>("volume", OnVolumeChanged);
        }
    }
}