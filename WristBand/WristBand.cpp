// Wristband.cpp : This file contains the 'main' function. Program execution begins and ends there.
//
#include <iostream>
#include <winsock2.h>
#include <ws2tcpip.h>
#include <string>
#include <thread>
#include <chrono>

#pragma comment(lib, "ws2_32.lib")

int main() {
	// 1. Initialiser Winsock
	WSADATA wsaData; // Struktur til at holde information om Winsock
	if (WSAStartup(MAKEWORD(2, 2), &wsaData) != 0) { // Tjek for fejl
		std::cout << "WSAStartup fejlede.\n"; // Hvis der er en fejl, udskriv en fejlmeddelelse
		return 1; // Afslut programmet med en fejlstatus
	}

	// 2. Opret socket
	SOCKET sock = socket(AF_INET, SOCK_STREAM, IPPROTO_TCP); // Opret en TCP socket
	if (sock == INVALID_SOCKET) { // Tjek for fejl
		std::cout << "Socket kunne ikke oprettes.\n"; // Hvis der er en fejl, udskriv en fejlmeddelelse
		WSACleanup(); // Ryd op i Winsock
		return 1; // Afslut programmet med en fejlstatus
	}

	// 3. Forbind til C# SocketServer på 127.0.0.1:2000
	sockaddr_in serverAddr; // Struktur til at holde serverens adresse
	serverAddr.sin_family = AF_INET; // Angiv adressefamilie (IPv4)
	serverAddr.sin_port = htons(2000); // Angiv portnummer (2000) i netværksbyteorden
	inet_pton(AF_INET, "10.133.45.127", &serverAddr.sin_addr); // Konverter IP-adressen fra tekst til binær form

	std::cout << "Forbinder til C# SocketServer paa port 2000...\n"; // Udskriv en besked om, at vi forsøger at forbinde
	if (connect(sock, (sockaddr*)&serverAddr, sizeof(serverAddr)) == SOCKET_ERROR) { // Forsøg at forbinde til serveren og tjek for fejl
		std::cout << "Forbindelse fejlede.\n"; // Hvis der er en fejl, udskriv en fejlmeddelelse
		closesocket(sock); // Luk socket
		WSACleanup(); // Ryd op i Winsock
		return 1; // Afslut programmet med en fejlstatus
	}

	std::cout << "Forbundet!\n"; // Udskriv en besked om, at forbindelsen er oprettet

	// 4. Send 10 test-beskeder (samme logik som i jeres C# RunClient)
	for (int i = 0; i < 10; ++i) { // Loop 10 gange for at sende testdata
		// Beregnet testdata
		float calculatedValue = 20.5f + (i * 1.5f); // Beregn en testværdi baseret på loopindekset
		std::string message = "C++ Data: " + std::to_string(calculatedValue); // Opret en beskedstreng med den beregnede værdi

		// Send til C#
		send(sock, message.c_str(), message.length(), 0); // Send beskeden til serveren
		std::cout << "Sendt: " + message << std::endl; // Udskriv en besked om, at beskeden er sendt

		// Modtag "ACK" retur fra C#
		char buffer[1024] = { 0 }; // Buffer til at modtage data fra serveren
		int bytesReceived = recv(sock, buffer, sizeof(buffer) - 1, 0); // Modtag data fra serveren og gem det i buffer
		if (bytesReceived > 0) { // Tjek om der er modtaget data
			std::cout << "Modtaget fra C# Server: " << buffer << std::endl; // Udskriv den modtagne besked
		}

		std::this_thread::sleep_for(std::chrono::milliseconds(1000)); // Vent 1 sekund før næste iteration
	}

	// 5. Luk socket
	closesocket(sock); // Luk socket
	WSACleanup(); // Ryd op i Winsock
	return 0; // Afslut programmet med successtatus
}